/* =====================================================================
   Legatus bridge
   ---------------------------------------------------------------------
   app.js is the prototype. We only changed its AI prompts, its reply formatter md()
   and its memory recall (which now calls window.legatusRecall). It expects:
     · localStorage to hold its state under the key 'legatus.v3'
     · window.claude.use('sample' | 'tts' | 'dictation') for AI, voices and the mic
     · window.legatusRecall(...) for memory found by meaning (optional: null = keyword recall)
     · sign-in and sign-up forms that it handles itself
   This file also relies on these names from app.js / index.html:
     element ids aForm, fName, fEmail, fPw, aSubmit, pErr, keep, gBtn, verifyBtn, otp, otpErr, resend,
     the <code> line inside .perm cards, and app.js's globals S (its state), pendingEmail, seedState(),
     save(), go() and toast().

   This file connects those three things to the C# server:
     1. State   — loads your saved state from the server before app.js starts,
                  and sends every save app.js makes to the server.
     2. Account — when you submit the sign-in or sign-up form or the 6-digit email code,
                  checks it with the server first, then lets app.js carry on as normal.
                  Also "Resend code" and "Continue with Google".
     3. AI      — window.claude: agent replies (server → Claude/Groq/Gemini/OpenRouter),
                  voices (the browser's speech engine) and the mic (server → Whisper).
                  Also window.legatusRecall: memory found by meaning (vector recall).
   When everything is ready it loads app.js.
   ===================================================================== */
(function () {
  'use strict';

  const STATE_KEY = 'legatus.v3';            // where app.js keeps its state
  const PENDING_KEY = 'legatus.v3.pending';  // '1' while a change hasn't reached the server yet
  const OWNER_KEY = 'legatus.v3.owner';      // email of the account the local copy belongs to
  const VERIFY_KEY = 'legatus.v3.verify';    // (sessionStorage) email waiting for its 6-digit code

  const writeLocal = Storage.prototype.setItem;   // the browser's own setItem, before we wrap it
  let signedIn = false;
  let account = null;            // { name, email } of the signed-in account
  let accountInfo = null;
  let lastSavedSigned = false;   // app.js's "signed" flag in its previous save (to notice sign-out)
  let aiStatus = { chat: false, transcribe: false, memory: false };
  let authOptions = { google: false };

  let pushTimer = null;              // waits for a quiet moment before saving
  let pushing = false;               // a save request is on its way
  let changedWhilePushing = false;   // app.js saved again while that request was running
  let warnedSaveFailed = false;      // show "couldn't save" only once

  const byId = id => document.getElementById(id);
  const readLocal = () => { try { return JSON.parse(localStorage.getItem(STATE_KEY) || 'null'); } catch { return null; } };
  const showToast = text => { if (typeof window.toast === 'function') window.toast(text); };

  function postJson(url, body) {
    return fetch(url, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) });
  }

  // keepalive lets a small save finish even while the tab is closing (browser limit: 64 KB).
  function putState(json) {
    return fetch('/api/state', {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: json,
      keepalive: new Blob([json]).size < 60000
    });
  }

  /* =====================================================================
     1. State
     ===================================================================== */

  // Every time app.js saves, the browser stores it as usual and we also queue a copy for the server.
  Storage.prototype.setItem = function (key, value) {
    writeLocal.call(this, key, value);
    if (this === window.localStorage && key === STATE_KEY) onAppSaved(value);
  };

  function onAppSaved(json) {
    if (!signedIn) return;
    let state;
    try { state = JSON.parse(json); } catch { return; }

    // app.js signs out by saving signed:false after signed:true.
    // (While a new account is being created it saves signed:false too; that is not a sign-out.)
    const wasSigned = lastSavedSigned;
    lastSavedSigned = state.signed === true;
    if (wasSigned && state.signed === false) { signOut(); return; }

    // "Reset to the starting demo" in Settings brings back the demo user (no email).
    // Put the real account back so the app keeps showing and saving the right name.
    if (state.user && !state.user.email && account) {
      S.user.name = account.name;
      S.user.email = account.email;
    }

    writeLocal.call(localStorage, PENDING_KEY, '1');
    clearTimeout(pushTimer);
    pushTimer = setTimeout(pushState, 800);   // wait for a quiet moment instead of saving on every keystroke
  }

  // Sends the latest local copy to the server. Only one request runs at a time.
  async function pushState() {
    if (pushing) { changedWhilePushing = true; return; }
    const json = localStorage.getItem(STATE_KEY);
    if (!json) return;

    pushing = true;
    changedWhilePushing = false;
    let retry = false;
    try {
      const res = await putState(json);
      if (res.status === 401) { sessionExpired(); return; }
      if (res.ok) {
        // Clear the flag only if nothing newer is waiting to be sent.
        if (localStorage.getItem(STATE_KEY) === json) localStorage.removeItem(PENDING_KEY);
      } else {
        console.warn('[Legatus] The server could not save (HTTP ' + res.status + '). Retrying soon.');
        if (!warnedSaveFailed) {
          warnedSaveFailed = true;
          showToast('Couldn\'t save to the server. Your changes are kept in this browser.');
        }
        retry = true;
      }
    } catch (e) {
      console.warn('[Legatus] Could not reach the server to save. Retrying soon.', e);
      retry = true;
    } finally {
      pushing = false;
    }
    if (changedWhilePushing || retry) {
      clearTimeout(pushTimer);
      pushTimer = setTimeout(pushState, retry ? 5000 : 0);
    }
  }

  // Save right away when the window is hidden or closed.
  document.addEventListener('visibilitychange', () => {
    if (document.visibilityState === 'hidden' && localStorage.getItem(PENDING_KEY)) {
      clearTimeout(pushTimer);
      pushState();
    }
  });

  // Replaces the local copy with the server's copy, unless the local copy has unsaved
  // changes from the same account (then the local copy wins and is sent up).
  function useServerState(serverJson) {
    const serverState = JSON.parse(serverJson);
    if (accountInfo) Object.assign(serverState.user, {
      plan: accountInfo.plan,
      isAdmin: accountInfo.isAdmin,
      usage: accountInfo.usage
    });
    account = { name: serverState.user.name, email: serverState.user.email };
    const sameOwner = localStorage.getItem(OWNER_KEY) === serverState.user.email;
    writeLocal.call(localStorage, OWNER_KEY, serverState.user.email);

    const local = readLocal();
    if (sameOwner && localStorage.getItem(PENDING_KEY) && local) {
      local.signed = true;
      writeLocal.call(localStorage, STATE_KEY, JSON.stringify(local));
      lastSavedSigned = true;
      pushState();
      return local;
    }
    writeLocal.call(localStorage, STATE_KEY, serverJson);
    localStorage.removeItem(PENDING_KEY);
    lastSavedSigned = true;
    return serverState;
  }

  // Makes sure app.js starts on the sign-in page.
  function markSignedOutLocally() {
    const local = readLocal();
    if (local && local.signed) {
      local.signed = false;
      writeLocal.call(localStorage, STATE_KEY, JSON.stringify(local));
    }
  }

  function clearLocal() {
    [STATE_KEY, PENDING_KEY, OWNER_KEY].forEach(k => localStorage.removeItem(k));
  }

  // A signed-in account with nothing saved yet (just verified, or a first Google sign-in):
  // start from the demo data with this account's name. app.js's next save sends it to the server.
  function startNewAccount(user) {
    signedIn = true;
    account = { name: user.name, email: user.email };
    clearLocal();
    writeLocal.call(localStorage, OWNER_KEY, user.email);
    S = seedState();
    S.user.name = user.name;
    S.user.email = user.email;
    S.user.plan = user.plan || 'Free';
    S.user.isAdmin = user.isAdmin === true;
    S.user.usage = user.usage || null;
    lastSavedSigned = false;   // so the save that marks it signed in isn't mistaken for a sign-out
  }

  // Sends any unsaved changes, then ends the session. Resolves true when the server has everything.
  async function leaveAccount() {
    signedIn = false;
    clearTimeout(pushTimer);
    let saved = !localStorage.getItem(PENDING_KEY);
    try {
      if (!saved) saved = (await putState(localStorage.getItem(STATE_KEY))).ok;
      await fetch('/api/auth/logout', { method: 'POST' });
    } catch (e) {
      console.warn('[Legatus] Sign-out could not reach the server.', e);
    }
    return saved;
  }

  async function signOut() {
    const saved = await leaveAccount();
    // Nothing of this account stays in the browser, unless the server didn't get the latest
    // changes: then they are kept and sent after the next sign-in to the same account.
    if (saved) clearLocal();
    location.replace('#home');
    location.reload();
  }

  function sessionExpired() {
    signedIn = false;
    markSignedOutLocally();   // unsaved changes stay (with the pending flag) and are sent after the next sign-in
    location.replace('#login');
    location.reload();
  }

  /* =====================================================================
     2. Account: the sign-in and sign-up forms
     ---------------------------------------------------------------------
     This listener runs before app.js's own handler (capture phase).
     If the form isn't filled in correctly, it does nothing and app.js
     shows its usual errors. Otherwise it asks the server first.
     ===================================================================== */

  const EMAIL = /^[^@\s]+@[^@\s]+\.[^@\s]+$/;   // the same rule app.js uses

  document.addEventListener('submit', async event => {
    const form = event.target;
    if (form.id !== 'aForm') return;

    const isSignUp = !!byId('fName');
    const email = byId('fEmail').value.trim();
    const password = byId('fPw').value;
    const name = isSignUp ? byId('fName').value.trim() : '';
    const filledIn = isSignUp
      ? EMAIL.test(email) && password.length >= 8 && /\d/.test(password) && name.length > 1
      : EMAIL.test(email) && password.length > 0;
    if (!filledIn) return;

    event.preventDefault();
    event.stopPropagation();   // app.js's handler runs later, only if the server says yes

    const button = byId('aSubmit');
    const label = button.textContent;
    button.disabled = true;
    button.textContent = isSignUp ? 'Creating account…' : 'Signing in…';

    const fail = message => {
      button.disabled = false;
      button.textContent = label;
      const error = byId('pErr');
      error.textContent = message;
      error.classList.remove('hidden');
    };

    try {
      const res = isSignUp
        ? await postJson('/api/auth/signup', { fullName: name, email, password })
        : await postJson('/api/auth/login', { email, password, keepSignedIn: !!byId('keep')?.classList.contains('on') });

      const body = await res.json().catch(() => ({}));   // sign-up answers 204, with no body

      // Signed up, or signed in to an account that was never verified: the server emailed a code.
      if (isSignUp ? res.ok : res.status === 403 && body.code === 'not_verified') {
        // Another account may still be signed in here. Save it and sign it out first,
        // so nothing of the new account is ever saved into it.
        if (signedIn && !(await leaveAccount())) {
          fail('Couldn\'t save the account that is signed in here. Try again.');
          return;
        }
        clearLocal();
        sessionStorage.setItem(VERIFY_KEY, email.toLowerCase());
        if (isSignUp) {
          // app.js remembers the name and email, then shows the code screen.
          S = seedState();
          form.onsubmit({ preventDefault() {} });
        } else {
          pendingEmail = email;   // app.js shows it (partly hidden) on the code screen
          location.hash = 'verify';
        }
        return;
      }

      if (!res.ok) {
        if (res.status === 401 && body.attempts === 12) {
          showLockoutNotice(false);
        } else if (body.code === 'account_locked' ||
                   body.code === 'account_suspended' && /blocked after 13 incorrect passwords/i.test(body.message || '')) {
          showLockoutNotice(true);
        }
        fail(res.status === 429 ? 'Too many attempts. Wait a minute and try again.' : body.message || 'Something went wrong. Try again.');
        return;
      }

      // Signing in: open this account's saved data.
      const stateRes = await fetch('/api/state');
      if (stateRes.status === 200) {
        signedIn = true;
        const state = useServerState(await stateRes.text());
        const page = state.onboarded ? (state.cur ? 'chat-' + state.cur : 'new') : 'welcome';
        location.replace('#' + page);
        location.reload();
      } else {
        // Verified earlier but nothing saved yet: app.js carries on as a normal sign-in.
        startNewAccount({ name: body.name, email: email.toLowerCase() });
        form.onsubmit({ preventDefault() {} });
      }
    } catch (e) {
      fail('Can\'t reach the Legatus server. Is it running?');
    }
  }, true);

  function showLockoutNotice(blocked) {
    const overlay = byId('authLockoutOverlay');
    if (!overlay) return;

    byId('authLockoutTitle').textContent = blocked ? 'Account Blocked' : 'Sign-in warning';
    byId('authLockoutMessage').textContent = blocked
      ? 'Your account has been blocked after 13 incorrect sign-in attempts. For your security, access is paused until an administrator reviews your account.'
      : 'This was your 12th incorrect sign-in attempt. One more incorrect attempt will block your account and require administrator approval.';
    byId('lockoutContinue').classList.toggle('hidden', blocked);
    byId('lockoutHome').classList.toggle('hidden', !blocked);
    overlay.classList.toggle('blocked', blocked);
    overlay.classList.toggle('warning', !blocked);
    overlay.classList.remove('hidden');
    (blocked ? byId('lockoutHome') : byId('lockoutContinue')).focus();
  }

  document.addEventListener('click', event => {
    if (!event.target.closest('#lockoutContinue')) return;
    byId('authLockoutOverlay').classList.add('hidden');
    byId('aSubmit')?.focus();
  }, true);

  document.addEventListener('submit', async event => {
    const form = event.target;
    if (form.id !== 'passwordResetRequestForm' && form.id !== 'passwordResetForm') return;

    event.preventDefault();
    event.stopPropagation();

    const requestOnly = form.id === 'passwordResetRequestForm';
    const email = byId('resetEmail').value.trim();
    const error = byId(requestOnly ? 'resetRequestErr' : 'resetPasswordErr');
    const button = byId(requestOnly ? 'requestResetButton' : 'confirmResetButton');
    error.classList.add('hidden');

    if (!EMAIL.test(email)) {
      error.textContent = 'Enter a valid email address.';
      error.classList.remove('hidden');
      return;
    }

    if (!requestOnly) {
      const code = byId('resetCode').value.trim();
      const password = byId('resetPassword').value;
      if (!/^\d{6}$/.test(code)) {
        error.textContent = 'Enter the 6-digit code from your email.';
        error.classList.remove('hidden');
        return;
      }
      if (password.length < 8 || !/\d/.test(password)) {
        error.textContent = 'Use at least 8 characters and include a number.';
        error.classList.remove('hidden');
        return;
      }
      if (password !== byId('resetPasswordConfirm').value) {
        error.textContent = 'The passwords do not match.';
        error.classList.remove('hidden');
        return;
      }
    }

    button.disabled = true;
    const originalLabel = button.textContent;
    button.textContent = requestOnly ? 'Sending…' : 'Resetting…';
    try {
      const res = requestOnly
        ? await postJson('/api/auth/password-reset/request', { email })
        : await postJson('/api/auth/password-reset/confirm', {
          email,
          code: byId('resetCode').value.trim(),
          newPassword: byId('resetPassword').value
        });
      const body = await res.json().catch(() => ({}));

      if (res.status === 429) {
        error.textContent = 'Too many attempts. Wait a minute and try again.';
      } else if (!res.ok) {
        error.textContent = body.message || 'Something went wrong. Try again.';
      } else if (requestOnly) {
        sessionStorage.setItem('legatus.password-reset.email', email.toLowerCase());
        location.hash = 'reset';
        return;
      } else {
        sessionStorage.removeItem('legatus.password-reset.email');
        S.user.email = email.toLowerCase();
        location.hash = 'login';
        showToast('Password reset. Sign in with your new password.');
        return;
      }
    } catch (e) {
      error.textContent = 'Can’t reach the Legatus server. Is it running?';
    }

    error.classList.remove('hidden');
    button.disabled = false;
    button.textContent = originalLabel;
  }, true);

  document.addEventListener('click', async event => {
    const link = event.target.closest('#resendPasswordReset');
    if (!link) return;

    event.preventDefault();
    event.stopPropagation();
    try {
      const res = await postJson('/api/auth/password-reset/request', {
        email: byId('resetEmail').value.trim()
      });
      const body = await res.json().catch(() => ({}));
      showToast(res.status === 429
        ? 'Too many attempts. Wait a minute and try again.'
        : res.ok
          ? 'If an account exists for that email, a new code was sent.'
          : body.message || 'Couldn’t send a new code. Try again.');
    } catch (e) {
      showToast('Can’t reach the Legatus server. Is it running?');
    }
  }, true);

  // The code screen: the server checks the 6 digits. Only a correct code lets app.js carry on.
  document.addEventListener('click', async event => {
    const button = event.target.closest('#verifyBtn');
    if (!button) return;
    event.preventDefault();
    event.stopPropagation();

    const email = sessionStorage.getItem(VERIFY_KEY) || '';
    const inputs = [...document.querySelectorAll('#otp input')];
    const error = byId('otpErr');
    button.disabled = true;   // also stops a second request from Enter
    error.classList.add('hidden');

    try {
      const res = await postJson('/api/auth/verify', { email, code: inputs.map(i => i.value).join('') });
      const body = await res.json().catch(() => ({}));
      if (res.ok) {
        sessionStorage.removeItem(VERIFY_KEY);
        startNewAccount({ name: body.name, email });
        button.onclick();   // app.js: marks the account signed in, saves, opens onboarding
        return;
      }
      error.textContent = res.status === 429 ? 'Too many attempts. Wait a minute and try again.' : body.message || 'Something went wrong. Try again.';
    } catch (e) {
      error.textContent = 'Can\'t reach the Legatus server. Is it running?';
    }
    error.classList.remove('hidden');
    inputs.forEach(i => { i.value = ''; });
    inputs[0]?.focus();
  }, true);

  // "Resend code" (app.js shows it 30 seconds after the code screen opens).
  document.addEventListener('click', async event => {
    const link = event.target.closest('#resend');
    if (!link || link.textContent !== 'Resend code') return;
    link.textContent = 'Sending…';
    try {
      const res = await postJson('/api/auth/resend', { email: sessionStorage.getItem(VERIFY_KEY) || '' });
      const body = await res.json().catch(() => ({}));
      showToast(res.ok ? 'We sent you a new code.' : body.message || 'Couldn\'t send a new code. Try again.');
    } catch (e) {
      showToast('Can\'t reach the Legatus server. Is it running?');
    }
    link.textContent = 'Resend code';
  }, true);

  // "Continue with Google": the server sends the browser to Google and back.
  document.addEventListener('click', event => {
    if (!event.target.closest('#gBtn')) return;
    event.preventDefault();
    event.stopPropagation();
    if (authOptions.google) location.href = '/api/auth/google';
    else showToast('Google sign-in isn\'t set up on this server. Use your email and password.');
  }, true);

  // In the desktop app, "Allow" on a desktop-control card really opens the app.
  document.addEventListener('click', event => {
    const button = event.target.closest('[data-perm]');
    if (!button || button.dataset.perm === 'deny' || !window.chrome?.webview) return;
    const command = button.closest('.perm')?.querySelector('code')?.textContent || '';
    const match = command.match(/desktop\.open\("([^"]+)"\)/);
    if (match) window.chrome.webview.postMessage({ type: 'open-app', app: match[1] });
  }, true);

  if (window.chrome?.webview) {
    window.chrome.webview.addEventListener('message', event => {
      if (event.data?.type === 'open-app-failed') showToast('Couldn\'t open ' + event.data.app + ' on this computer.');
    });
  }

  /* =====================================================================
     3. AI: window.claude.use(...)
     ===================================================================== */

  // ---- Agent replies ----
  // app.js calls sample(prompt, { onText, signal, modelTier }) and expects { text }.
  // onText is called with the whole reply so far, every time more arrives.
  async function sample(prompt, options = {}) {
    const res = await fetch('/api/ai/complete', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ prompt, tier: options.modelTier }),   // the server treats anything but 'quick' as 'default'
      signal: options.signal
    });

    if (!res.ok) {
      const body = await res.json().catch(() => ({}));
      if (res.status === 401) {
        sessionExpired();
        throw Object.assign(new Error('Your session ended. Sign in again'), { code: 'signed_out' });
      }
      // The server distinguishes per-minute rate limits from daily plan limits.
      const code = body.code || (res.status === 429 ? 'rate_limited' : 'ai_error');
      throw Object.assign(new Error(body.message || 'The AI service failed'), { code });
    }

    const reader = res.body.getReader();
    const decoder = new TextDecoder();
    let text = '';
    for (;;) {
      const { done, value } = await reader.read();
      if (done) break;
      text += decoder.decode(value, { stream: true });
      if (options.onText) options.onText({ text });
    }
    text += decoder.decode();
    return { text };
  }

  // ---- Vector recall (memory found by meaning) ----
  // app.js calls legatusRecall(query, { older: [...], about: [...], mine: [...] }, k) before a reply.
  // Returns { listName: [positions of the k closest texts] }, or null on any problem
  // (no Gemini key, Google down, no SQL Server 2025, slow answer) so app.js uses keyword recall.
  window.legatusRecall = async (query, lists, k, signal) => {
    if (!aiStatus.memory) return null;
    try {
      const res = await fetch('/api/memory/rank', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ query, lists, k }),
        signal: signal ? AbortSignal.any([signal, AbortSignal.timeout(6000)]) : AbortSignal.timeout(6000)   // Stop, or 6 s
      });
      if (!res.ok) return null;
      return (await res.json()).lists || null;
    } catch {
      return null;
    }
  };

  // ---- Voices (read the room aloud) ----
  // The prototype's four voice names, mapped to this computer's installed voices.
  const VOICE_STYLES = {
    buttery: { pick: 0, pitch: 0.95, rate: 0.97 },
    airy:    { pick: 1, pitch: 1.15, rate: 1.0 },
    glassy:  { pick: 2, pitch: 1.05, rate: 1.05 },
    rounded: { pick: 3, pitch: 0.85, rate: 0.95 }
  };
  const ttsListeners = [];
  const setTtsState = state => ttsListeners.forEach(listener => listener({ state }));

  function voiceFor(style) {
    const english = speechSynthesis.getVoices().filter(v => v.lang && v.lang.startsWith('en'));
    return english.length ? english[style.pick % english.length] : null;
  }

  const tts = {
    // speak('text', { voice }) or speak([{ text, voice }, ...]); resolves when it finishes.
    speak(input, options = {}) {
      const lines = typeof input === 'string' ? [{ text: input, voice: options.voice }] : input;
      speechSynthesis.cancel();
      return new Promise(resolve => {
        if (!lines.length) { resolve(); return; }
        lines.forEach((line, i) => {
          const style = VOICE_STYLES[line.voice] || VOICE_STYLES.buttery;
          const utterance = new SpeechSynthesisUtterance(line.text);
          utterance.voice = voiceFor(style);
          utterance.pitch = style.pitch;
          utterance.rate = style.rate;
          if (i === 0) utterance.onstart = () => setTtsState('speaking');
          if (i === lines.length - 1) utterance.onend = utterance.onerror = () => { setTtsState('idle'); resolve(); };
          speechSynthesis.speak(utterance);
        });
      });
    },
    stop() {
      speechSynthesis.cancel();
      setTtsState('idle');
      return Promise.resolve();
    },
    onState(listener) { ttsListeners.push(listener); }
  };

  // ---- Microphone ----
  // Records until you click the mic again, then the server turns it into text.
  const dictationListeners = { final: [], state: [] };
  let recorder = null;

  const dictation = {
    onPartial() {},   // the whole text arrives at the end, so there are no partial results
    onFinal(listener) { dictationListeners.final.push(listener); },
    onState(listener) { dictationListeners.state.push(listener); },

    async start() {
      let stream;
      try {
        stream = await navigator.mediaDevices.getUserMedia({ audio: true });
      } catch {
        throw Object.assign(new Error('Microphone permission was denied'), { code: 'not_granted' });
      }

      const chunks = [];
      const current = new MediaRecorder(stream);
      recorder = current;
      current.ondataavailable = e => { if (e.data.size) chunks.push(e.data); };
      current.onstop = async () => {
        stream.getTracks().forEach(track => track.stop());
        dictationListeners.state.forEach(listener => listener({ state: 'idle' }));

        const form = new FormData();
        form.append('audio', new Blob(chunks, { type: current.mimeType || 'audio/webm' }), 'speech.webm');
        try {
          const res = await fetch('/api/ai/transcribe', { method: 'POST', body: form });
          const body = await res.json();
          if (!res.ok) { showToast(body.message || 'Couldn\'t turn that into text'); return; }
          if (body.text) dictationListeners.final.forEach(listener => listener({ text: body.text }));
        } catch {
          showToast('Couldn\'t reach the server to turn that into text');
        }
      };

      current.start();
      dictationListeners.state.forEach(listener => listener({ state: 'listening' }));
    },

    async stop() {
      if (recorder && recorder.state !== 'inactive') recorder.stop();
    }
  };

  // A capability that isn't available resolves to null; app.js then hides that feature
  // (or, for 'sample', uses its built-in demo replies).
  window.claude = {
    use(name) {
      if (name === 'sample') return Promise.resolve(aiStatus.chat ? sample : null);
      if (name === 'tts') return Promise.resolve('speechSynthesis' in window ? tts : null);
      if (name === 'dictation') {
        const canRecord = aiStatus.transcribe && !!navigator.mediaDevices?.getUserMedia && 'MediaRecorder' in window;
        return Promise.resolve(canRecord ? dictation : null);
      }
      return Promise.resolve(null);
    }
  };

  /* =====================================================================
     Start: ask the server who is signed in, then load app.js
     ===================================================================== */

  async function start() {
    let newAccount = null;   // { name, email } when signed in but nothing is saved yet (first Google sign-in)
    try {
      const [stateRes, statusRes, optionsRes, meRes] =
        await Promise.all([
          fetch('/api/state'),
          fetch('/api/ai/status'),
          fetch('/api/auth/options'),
          fetch('/api/auth/me')
        ]);
      if (statusRes.ok) aiStatus = await statusRes.json();
      if (optionsRes.ok) authOptions = await optionsRes.json();
      if (meRes.ok) accountInfo = await meRes.json();

      if (stateRes.status === 200) {
        signedIn = true;
        useServerState(await stateRes.text());
      } else if (stateRes.status === 204) {
        if (accountInfo) newAccount = accountInfo;
        clearLocal();   // whatever this browser had belongs to someone else
      } else {
        markSignedOutLocally();
      }
    } catch (e) {
      console.warn('[Legatus] Can\'t reach the server. Showing the sign-in page.', e);
      markSignedOutLocally();
    }

    const script = document.createElement('script');
    script.src = 'js/app.js';
    script.onload = () => {
      // The server sends people back from Google to /?signin=google (or ?signin=google_failed).
      const signin = new URLSearchParams(location.search).get('signin');
      if (signin) history.replaceState(null, '', location.pathname + location.hash);

      if (newAccount) startNewAccount(newAccount);
      if (accountInfo && S?.user) {
        Object.assign(S.user, {
          name: accountInfo.name,
          email: accountInfo.email,
          plan: accountInfo.plan,
          hasPassword: accountInfo.hasPassword === true,
          isAdmin: accountInfo.isAdmin === true,
          usage: accountInfo.usage || null
        });
        renderUser();
        renderSide();
      }

      if (newAccount) {
        S.signed = true;
        save();          // app.js's save; it reaches the server through onAppSaved
        go('welcome');
      } else if (signin === 'google' && signedIn) {
        go(S.onboarded ? (S.cur ? 'chat-' + S.cur : 'new') : 'welcome');
      } else if (signin === 'google_failed') {
        showToast('Google sign-in didn\'t work. Try again, or use your email and password.');
      }
    };
    document.body.appendChild(script);
  }

  start();
})();
