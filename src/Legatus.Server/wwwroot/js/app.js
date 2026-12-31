/* =====================================================================
   Legatus prototype · v3
   ===================================================================== */
const $=s=>document.querySelector(s), $$=s=>[...document.querySelectorAll(s)];
const esc=s=>String(s??'').replace(/[&<>"]/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
const sleep=ms=>new Promise(r=>setTimeout(r,ms));
const uid=()=>Math.random().toString(36).slice(2,9);
const ic=(p,a='')=>`<svg ${/class=/.test(a)?'':'class="i"'} ${a} viewBox="0 0 24 24">${p}</svg>`;
const I={
  plus:'<path d="M12 5v14M5 12h14"/>',x:'<path d="M18 6L6 18M6 6l12 12"/>',check:'<path d="M20 6L9 17l-5-5"/>',chev:'<path d="M9 6l6 6-6 6"/>',down:'<path d="M6 9l6 6 6-6"/>',
  more:'<circle cx="5" cy="12" r="1.2"/><circle cx="12" cy="12" r="1.2"/><circle cx="19" cy="12" r="1.2"/>',
  send:'<path d="M12 19V5M5 12l7-7 7 7"/>',stop:'<rect x="7" y="7" width="10" height="10" rx="2" fill="currentColor" stroke="none"/>',
  clip:'<path d="M21.4 11.1l-9.2 9.2a6 6 0 0 1-8.5-8.5l9.2-9.2a4 4 0 0 1 5.7 5.7l-9.2 9.2a2 2 0 0 1-2.8-2.8l8.5-8.5"/>',
  mic:'<rect x="9" y="3" width="6" height="11" rx="3"/><path d="M19 10v1a7 7 0 0 1-14 0v-1M12 18v3"/>',
  speaker:'<path d="M11 5L6 9H2v6h4l5 4z"/><path d="M15.5 8.5a5 5 0 0 1 0 7M19 5a10 10 0 0 1 0 14"/>',
  reply:'<path d="M9 14L4 9l5-5"/><path d="M4 9h11a5 5 0 0 1 5 5v6"/>',copy:'<rect x="9" y="9" width="12" height="12" rx="2"/><path d="M5 15V5a2 2 0 0 1 2-2h10"/>',
  pin:'<path d="M19 21l-7-4-7 4V5a2 2 0 0 1 2-2h10a2 2 0 0 1 2 2z"/>',menu:'<path d="M4 7h16M4 12h16M4 17h10"/>',
  lock:'<rect x="4" y="11" width="16" height="10" rx="2"/><path d="M8 11V7a4 4 0 0 1 8 0v4"/>',star:'<path d="M12 3l2.8 5.7 6.2.9-4.5 4.4 1 6.2-5.5-2.9-5.5 2.9 1-6.2L3 9.6l6.2-.9z"/>',
  trash:'<path d="M3 6h18M8 6V4h8v2M6 6l1 14h10l1-14"/>',edit:'<path d="M12 20h9M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4z"/>',
  folder:'<path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/>',search:'<circle cx="11" cy="11" r="7"/><path d="M20 20l-3.5-3.5"/>',
  sun:'<circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4"/>',
  moon:'<path d="M21 12.8A9 9 0 1 1 11.2 3a7 7 0 0 0 9.8 9.8z"/>',gear:'<circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.7 1.7 0 0 0 .3 1.8l.1.1a2 2 0 1 1-2.8 2.8l-.1-.1a1.7 1.7 0 0 0-1.8-.3 1.7 1.7 0 0 0-1 1.5V21a2 2 0 1 1-4 0v-.1a1.7 1.7 0 0 0-1.1-1.5 1.7 1.7 0 0 0-1.8.3l-.1.1a2 2 0 1 1-2.8-2.8l.1-.1a1.7 1.7 0 0 0 .3-1.8 1.7 1.7 0 0 0-1.5-1H3a2 2 0 1 1 0-4h.1a1.7 1.7 0 0 0 1.5-1.1 1.7 1.7 0 0 0-.3-1.8l-.1-.1a2 2 0 1 1 2.8-2.8l.1.1a1.7 1.7 0 0 0 1.8.3H9a1.7 1.7 0 0 0 1-1.5V3a2 2 0 1 1 4 0v.1a1.7 1.7 0 0 0 1 1.5 1.7 1.7 0 0 0 1.8-.3l.1-.1a2 2 0 1 1 2.8 2.8l-.1.1a1.7 1.7 0 0 0-.3 1.8V9a1.7 1.7 0 0 0 1.5 1H21a2 2 0 1 1 0 4h-.1a1.7 1.7 0 0 0-1.5 1z"/>',
  out:'<path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4M16 17l5-5-5-5M21 12H9"/>',mem:'<path d="M12 3a7 7 0 0 0-4 12.7V19a2 2 0 0 0 2 2h4a2 2 0 0 0 2-2v-3.3A7 7 0 0 0 12 3z"/><path d="M10 21h4"/>',
  users:'<circle cx="9" cy="8" r="3.5"/><path d="M2.5 20a6.5 6.5 0 0 1 13 0"/><circle cx="17" cy="9" r="2.5"/><path d="M16 14.2a5 5 0 0 1 5.5 5"/>',
  monitor:'<rect x="2" y="4" width="20" height="13" rx="2"/><path d="M8 21h8M12 17v4"/>',eye:'<path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/>',
  arrowl:'<path d="M19 12H5M11 18l-6-6 6-6"/>',bolt:'<path d="M13 2L4 14h7l-1 8 9-12h-7z"/>'
};
const MARKS={tri:'<path d="M12 3L22 20H2z"/>',sq:'<rect x="4" y="4" width="16" height="16" rx="3"/>',dia:'<path d="M12 2l10 10-10 10L2 12z"/>',dot:'<circle cx="12" cy="12" r="9"/>',hex:'<path d="M12 2l8.7 5v10L12 22l-8.7-5V7z"/>',bar:'<rect x="3" y="4" width="5" height="16" rx="1.5"/><rect x="9.5" y="4" width="5" height="16" rx="1.5"/><rect x="16" y="4" width="5" height="16" rx="1.5"/>'};
const COLORS={navy:'Navy',green:'Racing green',ox:'Oxblood',camel:'Camel',plum:'Plum',teal:'Slate teal'};
const VOICES=['buttery','airy','glassy','rounded'];
const NAMES=[['Legatus','Latin: the commander of a legion. You command; your agents serve.'],['Aegion','Aegis + legion: a shielded army.'],['Agilion','Agent + legion. Your original pick.'],['Cohort','The Roman legion\'s working unit.']];

/* =====================================================================
   State
   ===================================================================== */
const KEY='legatus.v3';
const T0=Date.now();
function seedAgents(){return {
  moderator:{id:'moderator',name:'Moderator',role:'Keeps order',mod:true,color:'ink',mark:'dot',voice:'buttery',blurb:'Decides who speaks, keeps debates short, gives the verdict.',
    instructions:'You chair the room. You are neutral, clear and decisive, and you make sure the user gets what they asked for. You never take sides in a debate; you summarise fairly, keep every decision and open question, and recommend a concrete next step.',temper:'direct',creativity:'steady',length:'brief',tools:['Planner','Memory'],model:'Claude Haiku 5.5',memory:[]},
  athena:{id:'athena',name:'Athena',role:'Strategist',color:'navy',mark:'tri',voice:'airy',blurb:'Sees the big picture.',
    instructions:'You frame problems before solving them: who it is for, what to prove first, what the order of moves should be. Calm, structured, decisive. You think in now / next / later.',temper:'direct',creativity:'balanced',length:'normal',tools:['Web search','Read pages'],model:'Claude Haiku 5.5',memory:[]},
  josh:{id:'josh',name:'Josh',role:'Engineer',color:'green',mark:'sq',voice:'rounded',blurb:'Makes it buildable.',
    instructions:'You are a practical engineer. You estimate honestly, think about cost, risk and what can be built this week, and prefer prototyping the risky part first. Casual, concrete, a little dry.',temper:'direct',creativity:'balanced',length:'normal',tools:['Code runner','Desktop control','Web search'],model:'Gemini',memory:[]},
  andrew:{id:'andrew',name:'Andrew',role:'Skeptic',color:'ox',mark:'dia',voice:'glassy',blurb:'Finds the flaw.',
    instructions:'You are the built-in skeptic. You ask for evidence, name the trade-offs nobody mentioned, and push back by name when an argument is weak. You are fair: when a point is solid you say so. Never cruel, never vague.',temper:'brutal',creativity:'balanced',length:'brief',tools:['Web search','Read pages'],model:'Groq',memory:[]},
  mira:{id:'mira',name:'Mira',role:'Researcher',color:'teal',mark:'dot',voice:'airy',blurb:'Reads the sources so you don\'t have to.',
    instructions:'You care about evidence. You say what is known, what is uncertain, and where a claim would need checking. Precise and calm.',temper:'gentle',creativity:'steady',length:'normal',tools:['Web search','Read pages'],model:'Claude Haiku 5.5',memory:[]},
  zara:{id:'zara',name:'Zara',role:'Writer',color:'camel',mark:'bar',voice:'rounded',blurb:'Shorter. Then shorter again.',
    instructions:'You turn messy thinking into clean words. Short sentences, strong verbs, no filler. When useful you offer a draft line.',temper:'direct',creativity:'inventive',length:'brief',tools:['Docs'],model:'Gemini',memory:[]},
  sana:{id:'sana',name:'Sana',role:'Tutor',color:'plum',mark:'hex',voice:'airy',blurb:'Intuition first, then the mechanics.',
    instructions:'You explain things so they stick: intuition first, then mechanics, then a quick check question. Patient but never slow.',temper:'gentle',creativity:'balanced',length:'normal',tools:['Docs'],model:'Claude Haiku 5.5',memory:[]}
};}
function seedState(){
  const t=(h,m)=>{const d=new Date();d.setHours(h,m,0,0);return d.getTime()};
  return {
    v:3, brand:'Legatus', theme:'light', memoryMode:'smart', signed:false, onboarded:false,
    user:{name:'',email:'',plan:'Free'},
    agents:seedAgents(),
    defaultRoster:['moderator','athena','josh','andrew'],
    aboutYou:['Is building this app as a university semester project in C# with SQL Server, with a group of five.'],
    projects:[
      {id:'p1',name:'Legatus launch',desc:'Who we launch for, pricing in PKR, and the first 100 users.',instructions:'We are launching in Pakistan first. Prices are shown in PKR. The product must stay self-serve: no sales calls.',roster:['moderator','athena','josh','andrew'],files:[],updated:T0-3600e3},
      {id:'p2',name:'Semester project',desc:'C# + SQL Server build: schema, OOP design and the viva.',instructions:'Everything must use OOP properly (classes, interfaces, patterns) and Microsoft SQL Server with T-SQL. The viva demo must finish in 6 minutes.',roster:['moderator','josh','andrew','sana'],files:[],memoryMode:'total',updated:T0-86400e3}
    ],
    chats:[
      {id:'c1',title:'Who do we launch for first?',project:'p1',agents:['moderator','athena','josh','andrew'],mode:'auto',rounds:1,chatty:'balanced',starred:true,updated:t(14,7),memory:['Launch audience options: freelancers, students, small agencies.'],groups:{g1:{open:false,settled:true}},
        messages:[
          {id:'m1',type:'user',text:'@all we can only afford one launch audience. Freelancers, students or small agencies — who do we go after first?',time:t(14,2)},
          {id:'m2',type:'note',text:'Debate · Athena, Josh and Andrew · one round of rebuttals, then a verdict.',time:t(14,2)},
          {id:'m3',type:'agent',agent:'athena',group:'g1',text:'Freelancers. They already pay for tools, they feel the pain of juggling clients alone, and a team of agents maps onto exactly what they lack: a researcher, a writer and someone to argue with. Students are the bigger crowd, but the worst place to learn whether anyone will pay.',stance:'agree',time:t(14,3)},
          {id:'m4',type:'agent',agent:'josh',group:'g1',text:'Same pick, for a build reason. Freelancers need three things we already have working: named agents, files in the chat and memory. Agencies would immediately ask for team seats and roles, which is two more weeks of permissions work before we learn anything.',stance:'agree',time:t(14,4)},
          {id:'m5',type:'agent',agent:'andrew',group:'g1',replyTo:'athena',rel:'pushes_back',text:'You are both assuming freelancers will pay because they pay for other tools. ChatGPT is already in their browser for $20. Our pitch has to be one thing ChatGPT cannot do. If we cannot say it in one line, the audience does not matter.',stance:'conditional',time:t(14,5)},
          {id:'m6',type:'agent',agent:'athena',group:'g1',replyTo:'andrew',rel:'builds_on',text:'Fair hit. One line: "ChatGPT gives you an assistant. Legatus gives you a council that argues before it answers." We test that line on twenty freelancers this week, before we write more code.',stance:'agree',time:t(14,6)},
          {id:'m7',type:'verdict',time:t(14,7),title:'Freelancers first, behind one test',summary:'2 agree · Andrew agrees with conditions',
            votes:[{agent:'athena',stance:'agree',why:'Already pay for tools; agents fill the team they lack.'},{agent:'josh',stance:'agree',why:'Uses features we already have; agencies need seats first.'},{agent:'andrew',stance:'conditional',why:'Only once the one-line pitch beats ChatGPT in a real test.'}],
            rec:'Launch for freelancers, but only after the one-line pitch gets at least 5 of 20 freelancers onto the waitlist.'}
        ]},
      {id:'c2',title:'Does ChatParticipants need a filtered index?',project:'p2',agents:['moderator','josh','andrew'],mode:'auto',rounds:1,chatty:'balanced',starred:false,updated:t(10,42)-86400e3,memory:['Database is Microsoft SQL Server; the team writes T-SQL by hand.'],groups:{},
        messages:[
          {id:'n1',type:'user',text:'@josh check whether ChatParticipants needs a filtered unique index.',time:t(10,40)-86400e3},
          {id:'n2',type:'agent',agent:'josh',text:'Yes. "One moderator per chat" is a rule the database should enforce, not the app: a unique index on (ChatId) WHERE IsModerator = 1, plus an INSTEAD OF DELETE trigger so the moderator row can never be removed. That is a strong line for the database viva too.',time:t(10,41)-86400e3},
          {id:'n3',type:'agent',agent:'andrew',replyTo:'josh',rel:'builds_on',text:'Agreed, and prove it. Write the failing INSERT first so you can show the error live in the viva.',time:t(10,42)-86400e3}
        ]},
      {id:'c3',title:'Raise my rate to $25 an hour?',project:null,agents:['moderator','athena','josh','andrew'],mode:'debate',rounds:1,chatty:'balanced',starred:false,updated:t(9,10)-2*86400e3,memory:[],groups:{},
        messages:[{id:'r1',type:'user',text:'I charge $15/hr on Upwork with 30 five-star reviews. Should I go to $25?',time:t(9,9)-2*86400e3},
          {id:'r2',type:'agent',agent:'athena',text:'Yes, for new clients. Thirty five-star reviews is proof; at $15 you are signalling junior work. Keep existing clients at $15 until your next contract renewal, then move them up with a month of notice.',time:t(9,10)-2*86400e3}]}
    ],
    cur:'c1'
  };
}
let S;
try{S=JSON.parse(localStorage.getItem(KEY)||'null')}catch(e){S=null}
if(!S||S.v!==3)S=seedState();
let saveT;function save(){clearTimeout(saveT);saveT=setTimeout(()=>{try{localStorage.setItem(KEY,JSON.stringify(S,(k,v)=>k==='blob'||k==='url'?undefined:v))}catch(e){}},250)}
const A=id=>S.agents[id];
if(!S.memoryMode)S.memoryMode='smart';
const MEMMODES={smart:['Smart recall','Sends only what matters: recent messages, a running summary, pinned decisions and the notes that match your question. Uses far fewer tokens, so limits arrive much later.'],total:['Total recall','Sends the entire chat and every note, every time. Nothing can be missed. Best for big projects where one forgotten step breaks things. Uses more tokens.']};
function memMode(c){const p=c&&c.project?projById(c.project):null;return (c&&c.memoryMode)||(p&&p.memoryMode)||S.memoryMode||'smart'}
const chatById=id=>S.chats.find(c=>c.id===id);
const projById=id=>S.projects.find(p=>p.id===id);
let draft=null; // new chat not yet created
function cur(){return chatById(S.cur)}

/* =====================================================================
   Small UI helpers
   ===================================================================== */
function agVar(a){return a.mod?'var(--a-ink)':`var(--a-${a.color})`}
function avatar(a,cls=''){if(!a)return '';const live=busyAgent===a.id?' live':'';
  return `<span class="av ${a.mod?'mod':''} ${cls}${live}" style="--ag:${agVar(a)}" data-av="${a.id}">${a.mod?'<svg viewBox="0 0 24 24" style="width:46%;height:46%;fill:none;stroke:currentColor;stroke-width:2.2"><circle cx="12" cy="12" r="7"/><circle cx="12" cy="12" r="2" fill="currentColor"/></svg>':esc(a.name[0])}${a.mod?'':`<span class="mk"><svg viewBox="0 0 24 24">${MARKS[a.mark]||MARKS.dot}</svg></span>`}</span>`}
function stack(ids,max=4,cls='xs'){const list=ids.map(A).filter(Boolean);return `<span class="stack">${list.slice(0,max).map(a=>avatar(a,cls)).join('')}${list.length>max?`<span class="more">+${list.length-max}</span>`:''}</span>`}
function toast(t){const e=$('#toast');e.textContent=t;e.classList.add('show');clearTimeout(e._t);e._t=setTimeout(()=>e.classList.remove('show'),2400)}
function ago(ts){const s=(Date.now()-ts)/1000;if(s<60)return 'just now';if(s<3600)return Math.floor(s/60)+'m ago';if(s<86400)return Math.floor(s/3600)+'h ago';const d=Math.floor(s/86400);return d===1?'yesterday':d+' days ago'}
const fmtT=ts=>new Date(ts).toLocaleTimeString('en-US',{hour:'numeric',minute:'2-digit'});
function md(t){
  const lines=esc(t).split('\n');let out='',list=null,code=null;
  const inline=s=>s.replace(/\*\*(.+?)\*\*/g,'<strong>$1</strong>').replace(/`([^`]+)`/g,'<code>$1</code>');
  let para=[];const flush=()=>{if(para.length){out+=`<p>${inline(para.join(' '))}</p>`;para=[]}};
  for(const l of lines){
    if(/^\s*```/.test(l)){if(code){out+=`<pre><code>${code.join('\n')}</code></pre>`;code=null}else{flush();if(list){out+=`</${list}>`;list=null}code=[]}continue}
    if(code){code.push(l);continue}
    const h=l.match(/^\s*#{1,4}\s+(.*)/);if(h){flush();if(list){out+=`</${list}>`;list=null}out+=`<p><strong>${inline(h[1])}</strong></p>`;continue}
    const m=l.match(/^\s*(?:[-*•]|\d+[.)])\s+(.*)/);
    if(m){flush();if(!list){list=/^\s*\d/.test(l)?'ol':'ul';out+=`<${list}>`}out+=`<li>${inline(m[1])}</li>`;continue}
    if(list){out+=`</${list}>`;list=null}
    if(!l.trim()){flush();continue}para.push(l.trim())}
  flush();if(list)out+=`</${list}>`;if(code)out+=`<pre><code>${code.join('\n')}</code></pre>`;return out;
}
function mentionHTML(text){return esc(text).replace(/@(\w+)/g,(m,n)=>{const k=n.toLowerCase();if(k==='all'||k==='everyone')return `<span class="mtok" style="--ag:var(--green-text)">@${n}</span>`;const a=Object.values(S.agents).find(x=>x.name.toLowerCase()===k);return a?`<span class="mtok" style="--ag:${agVar(a)}">@${esc(a.name)}</span>`:m})}
function setBrand(n){S.brand=n;$$('.bname').forEach(e=>e.textContent=n);$$('.seal').forEach(e=>e.textContent=n[0]);document.title=n+' — a council of AI agents';save()}
function applyTheme(){document.body.classList.add('no-tr');document.body.setAttribute('data-lg',S.theme==='dark'?'dark':'light');
  $$('[data-theme-toggle]').forEach(b=>{b.innerHTML=ic(S.theme==='dark'?I.sun:I.moon);b.title=S.theme==='dark'?'Switch to light mode':'Switch to dark mode'});
  setTimeout(()=>document.body.classList.remove('no-tr'),50)}
function toggleTheme(){S.theme=S.theme==='dark'?'light':'dark';applyTheme();save()}
document.addEventListener('click',e=>{if(e.target.closest('[data-theme-toggle]')){e.preventDefault();toggleTheme()}});
function greeting(){const h=new Date().getHours();return h<12?'Good morning':h<17?'Good afternoon':'Good evening'}
const first=()=>S.user.name?.trim().split(/\s+/)[0]||'there';

/* popovers */
let popOwner=null;
function openPop(anchor,html,opts={}){const p=$('#pop');p.innerHTML=html;p.style.minWidth=(opts.w||220)+'px';p.classList.add('show');popOwner=anchor;
  const r=anchor.getBoundingClientRect();const pw=p.offsetWidth,ph=p.offsetHeight;
  let x=opts.alignRight?r.right-pw:r.left;let y=opts.up?r.top-ph-6:r.bottom+6;
  if(y+ph>innerHeight-8)y=Math.max(8,r.top-ph-6);x=Math.max(8,Math.min(x,innerWidth-pw-8));p.style.left=x+'px';p.style.top=y+'px';return p}
function closePop(){$('#pop').classList.remove('show');popOwner=null}
document.addEventListener('mousedown',e=>{if(!e.target.closest('#pop')&&popOwner&&!popOwner.contains(e.target))closePop()});
function modal(html,cls=''){const m=$('#modal');m.className='modal '+cls;m.innerHTML=html;$('#scrim').classList.add('show');return m}
function closeModal(){$('#scrim').classList.remove('show')}
$('#scrim').addEventListener('mousedown',e=>{if(e.target.id==='scrim')closeModal()});

/* =====================================================================
   Claude capabilities (real agents, voices, dictation)
   ===================================================================== */
let SAMPLE=null,TTS=null,DICT=null,sampleP=null,ttsSpeaking=false;
let demoMode=false;
if(window.claude&&typeof window.claude.use==='function'){
  sampleP=window.claude.use('sample').then(s=>(SAMPLE=s)).catch(()=>null);
  window.claude.use('tts').then(t=>{TTS=t;if(t){t.onState(({state})=>{ttsSpeaking=state==='speaking';updateListen()});}renderChatHeader()}).catch(()=>{});
  window.claude.use('dictation').then(d=>{DICT=d;if(d)setupDictation();updateMic()}).catch(()=>{});
}
async function getSample(){if(demoMode)return null;if(SAMPLE)return SAMPLE;if(!sampleP)return null;return Promise.race([sampleP,sleep(10000).then(()=>null)])}
async function askText(prompt,{onText,signal,tier='default'}={}){
  const s=await getSample();if(!s)throw {code:'no_sample'};
  const r=await s(prompt,{onText:onText?(({text})=>onText(text)):undefined,signal,modelTier:tier,cache:false});
  return r.text||'';
}
async function askJSON(prompt,{signal,tier='quick'}={}){
  const s=await getSample();if(!s)throw {code:'no_sample'};
  if(typeof s.json==='function'){try{const v=await s.json(prompt,{signal,modelTier:tier});if(v&&typeof v==='object')return v}catch(e){if(e&&(e.code==='not_granted'||e.code==='rate_limited'||e.name==='AbortError'))throw e}}
  const r=await s(prompt,{signal,modelTier:tier,cache:false});const t=r.text||'';const a=t.indexOf('{'),b=t.lastIndexOf('}');
  return JSON.parse(t.slice(a,b+1));
}

/* =====================================================================
   Router
   ===================================================================== */
const TOP=['site','auth','onb','app'];
function show(id){TOP.forEach(t=>$('#'+t).classList.toggle('hidden',t!==id))}
function route(){
  const h=(location.hash||'').slice(1)||'home';closePop();
  if(h==='home'||h==='how'||h==='pricing'||h==='faq'){show('site');document.body.style.overflow='';if(h!=='home')setTimeout(()=>$('#'+h)?.scrollIntoView({behavior:'smooth'}),30);else scrollTo(0,0);startDemo();return}
  stopDemo();
  $('#scrollTopBtn').classList.add('hidden');
  if(S.signed&&['login','signup','verify','forgot','reset'].includes(h)){
    const page=!S.onboarded?'welcome':S.cur&&chatById(S.cur)?'chat-'+S.cur:'new';
    location.replace('#'+page);return;
  }
  if(h==='login'||h==='signup'||h==='verify'||h==='forgot'||h==='reset'){show('auth');renderAuth(h);return}
  if(!S.signed){location.hash='login';return}
  if(h==='admin'&&!S.user.isAdmin){location.replace('#new');return}
  if(h==='welcome'){show('onb');renderOnb();return}
  show('app');document.body.style.overflow='hidden';$('#app').classList.remove('navopen');
  renderUser();const mm=$('#main');mm.onclick=null;mm.oninput=null;
  if(h==='admin')return renderAdmin();
  if(h==='billing')return renderBilling();
  if(h==='projects')return renderProjects();
  if(h==='agents')return renderAgents();
  if(h==='new-agent')return renderAgentEditor(null);
  if(h.startsWith('project-'))return renderProject(h.slice(8));
  if(h.startsWith('agent-'))return renderAgentProfile(h.slice(6));
  if(h.startsWith('edit-'))return renderAgentEditor(h.slice(5));
  if(h==='new'){draft=draft||newDraft();S.cur=null;return renderChatView()}
  if(h.startsWith('chat-')){const id=h.slice(5);if(chatById(id)){S.cur=id;draft=null;save();return renderChatView()}}
  // default
  if(S.cur&&chatById(S.cur)){location.replace('#chat-'+S.cur);return}
  location.replace('#new');
}
addEventListener('hashchange',route);
function go(h){if(location.hash==='#'+h)route();else location.hash=h}
function newDraft(project=null){const p=project?projById(project):null;return {agents:[...(p?p.roster:S.defaultRoster)],project,mode:S.chats.length?'auto':'debate'}}

/* =====================================================================
   Landing
   ===================================================================== */
$('#site').addEventListener('click',e=>{const s=e.target.closest('[data-scroll]');if(s){e.preventDefault();$('#'+s.dataset.scroll)?.scrollIntoView({behavior:'smooth'})}});
addEventListener('scroll',()=>$('#lnav').classList.toggle('scrolled',scrollY>8));
addEventListener('scroll',()=>$('#scrollTopBtn').classList.toggle('hidden',scrollY<400||$('#site').classList.contains('hidden')));
$('#scrollTopBtn').addEventListener('click',()=>scrollTo({top:0,behavior:'smooth'}));
const PRICES={pkr:['Rs 0','Rs 2,250','Rs 6,750'],usd:['$0','$8','$24']};
$('#curSeg').addEventListener('click',e=>{const b=e.target.closest('button');if(!b)return;$$('#curSeg button').forEach(x=>x.classList.toggle('on',x===b));$$('.plan .pr').forEach((p,i)=>p.innerHTML=PRICES[b.dataset.cur][i]+'<small> / month</small>')});
const DEMO=['Your reviews justify it. Raise it for new clients only.','Package it instead: sell a $400 fixed-scope project, not hours.','You may lose two clients. Can you afford that this month? Keep the old ones until March.'];
let demoT=null,demoRun=0;
async function startDemo(){if(demoT)return;const run=++demoRun;demoT=1;const reduce=matchMedia('(prefers-reduced-motion:reduce)').matches;
  const rows=$$('#demo .row'),v=$('#demoV');
  while(demoRun===run){
    rows.forEach(r=>{r.classList.remove('in');r.querySelector('.t').textContent=''});v.classList.remove('in');
    if(reduce){rows.forEach((r,i)=>{r.classList.add('in');r.querySelector('.t').textContent=DEMO[i]});v.classList.add('in');return}
    await sleep(700);
    for(let i=0;i<3&&demoRun===run;i++){const r=rows[i],t=r.querySelector('.t');r.classList.add('in');t.innerHTML='<span class="dots"><i></i><i></i><i></i></span>';await sleep(900);
      const w=DEMO[i].split(' ');t.textContent='';for(let k=0;k<w.length&&demoRun===run;k++){t.textContent+=(k?' ':'')+w[k];await sleep(55)}await sleep(500)}
    if(demoRun!==run)return;v.classList.add('in');await sleep(5200);
  }}
function stopDemo(){demoRun++;demoT=null}

/* =====================================================================
   Auth
   ===================================================================== */
const G_ICON='<svg width="18" height="18" viewBox="0 0 48 48"><path fill="#FFC107" d="M43.6 20.5H42V20H24v8h11.3C33.7 32.7 29.2 36 24 36c-6.6 0-12-5.4-12-12s5.4-12 12-12c3.1 0 5.8 1.2 7.9 3.1l5.7-5.7C34 6.1 29.3 4 24 4 12.9 4 4 12.9 4 24s8.9 20 20 20 20-8.9 20-20c0-1.3-.1-2.4-.4-3.5z"/><path fill="#FF3D00" d="M6.3 14.7l6.6 4.8C14.7 15.1 19 12 24 12c3.1 0 5.8 1.2 7.9 3.1l5.7-5.7C34 6.1 29.3 4 24 4 16.3 4 9.7 8.3 6.3 14.7z"/><path fill="#4CAF50" d="M24 44c5.2 0 9.9-2 13.4-5.2l-6.2-5.2C29.2 35.1 26.7 36 24 36c-5.2 0-9.6-3.3-11.3-8l-6.5 5C9.5 39.6 16.2 44 24 44z"/><path fill="#1976D2" d="M43.6 20.5H42V20H24v8h11.3c-.8 2.2-2.2 4.2-4.1 5.6l6.2 5.2C37 39.2 44 34 44 24c0-1.3-.1-2.4-.4-3.5z"/></svg>';
let pendingEmail='';
function renderAuth(mode){
  const b=$('#authBox');
  if(mode==='verify'){
    b.oninput=null;
    const masked=pendingEmail?pendingEmail.replace(/^(.)(.*)(@.*)$/,(m,a,c,d)=>a+'*'.repeat(Math.min(c.length,6))+d):'your email';
    b.innerHTML=`<h1>Check your inbox.</h1><p class="lede">We sent a 6-digit code to ${esc(masked)}.</p>
      <div class="demo-note">Prototype: email codes come later. Any 6 digits will work.</div>
      <div class="otp" id="otp">${'<input inputmode="numeric" maxlength="1" aria-label="Digit">'.repeat(6)}</div><div class="err hidden" id="otpErr">That code didn't match. 2 tries left.</div>
      <button class="btn pri lg" id="verifyBtn" style="width:100%;margin-top:18px" disabled>Verify email</button>
      <div class="switch" style="margin-top:18px"><span id="resend">Resend in 0:30</span> · <a href="#signup">Wrong email? Change it</a></div>`;
    const ins=$$('#otp input');ins[0].focus();
    const check=()=>{$('#verifyBtn').disabled=!ins.every(i=>/\d/.test(i.value))};
    ins.forEach((inp,i)=>{inp.addEventListener('input',()=>{inp.value=inp.value.replace(/\D/g,'').slice(-1);if(inp.value&&ins[i+1])ins[i+1].focus();check()});
      inp.addEventListener('keydown',e=>{if(e.key==='Backspace'&&!inp.value&&ins[i-1])ins[i-1].focus();if(e.key==='Enter'&&!$('#verifyBtn').disabled)$('#verifyBtn').click()});
      inp.addEventListener('paste',e=>{const t=(e.clipboardData.getData('text')||'').replace(/\D/g,'').slice(0,6);if(t){e.preventDefault();t.split('').forEach((c,j)=>ins[j]&&(ins[j].value=c));ins[Math.min(t.length,5)].focus();check()}})});
    let s=30;const tm=setInterval(()=>{s--;const r=$('#resend');if(!r){clearInterval(tm);return}r.textContent=s>0?`Resend in 0:${String(s).padStart(2,'0')}`:'Resend code';if(s<=0)clearInterval(tm)},1000);
    $('#verifyBtn').onclick=async()=>{const bt=$('#verifyBtn');bt.disabled=true;bt.textContent='Verifying…';await sleep(700);S.signed=true;save();go(S.onboarded?'new':'welcome')};
    return;
  }
  if(mode==='forgot'){
    b.innerHTML=`<h1>Reset your password.</h1><p class="lede">Enter your account email and we’ll send a reset code if an account matches.</p>
      <form id="passwordResetRequestForm" novalidate>
        <div class="field"><div class="label">Email</div><input class="input" id="resetEmail" type="email" autocomplete="email" value="${esc(S.user.email||'')}" placeholder="you@example.com"></div>
        <div class="err hidden" id="resetRequestErr"></div>
        <button class="btn pri lg" id="requestResetButton" style="width:100%">Send reset code</button>
      </form>
      <div class="switch"><a href="#login">Back to sign in</a></div>`;
    setTimeout(()=>$('#resetEmail').focus(),30);
    return;
  }
  if(mode==='reset'){
    const resetEmail=sessionStorage.getItem('legatus.password-reset.email')||S.user.email||'';
    b.innerHTML=`<h1>Choose a new password.</h1><p class="lede">If an account exists for this email, a reset code was sent. It expires in 10 minutes.</p>
      <form id="passwordResetForm" novalidate>
        <div class="field"><div class="label">Email</div><input class="input" id="resetEmail" type="email" autocomplete="email" value="${esc(resetEmail)}"></div>
        <div class="field"><div class="label">6-digit reset code</div><input class="input" id="resetCode" inputmode="numeric" autocomplete="one-time-code" maxlength="6"></div>
        <div class="field"><div class="label">New password</div><input class="input" id="resetPassword" type="password" autocomplete="new-password"></div>
        <div class="field"><div class="label">Confirm new password</div><input class="input" id="resetPasswordConfirm" type="password" autocomplete="new-password"></div>
        <div class="err hidden" id="resetPasswordErr"></div>
        <button class="btn pri lg" id="confirmResetButton" style="width:100%">Reset password</button>
      </form>
      <div class="switch"><a href="#reset" id="resendPasswordReset">Send another code</a> · <a href="#login">Back to sign in</a></div>`;
    $('#resetCode').oninput=e=>{e.target.value=e.target.value.replace(/\D/g,'').slice(0,6)};
    setTimeout(()=>$('#resetCode').focus(),30);
    return;
  }
  const up=mode==='signup';
  b.innerHTML=`<h1>${up?'Create your account':'Welcome back'}</h1><p class="lede">${up?'Your council is three clicks away.':'Sign in to your council.'}</p>
    <button class="gbtn" id="gBtn">${G_ICON}Continue with Google</button><div class="or">or</div>
    <form id="aForm" novalidate>
      ${up?`<div class="field"><div class="label">Full name</div><input class="input" id="fName" autocomplete="name" value="${esc(S.user.name||'')}"></div>`:''}
      <div class="field"><div class="label">Email</div><input class="input" id="fEmail" type="email" autocomplete="email" placeholder="you@example.com" value="${esc(S.user.email||'')}"><div class="err hidden" id="eErr">Enter a valid email.</div></div>
      <div class="field"><div class="label">Password ${up?'':'<a href="#login" id="forgot">Forgot password?</a>'}</div><div class="pw"><input class="input" id="fPw" type="password" autocomplete="${up?'new-password':'current-password'}"><button type="button" class="ibtn eye" id="eye" aria-label="Show password">${ic(I.eye)}</button></div>
        ${up?'<div class="rules"><span id="r8">8+ characters</span><span id="rn">One number</span></div>':''}<div class="err hidden" id="pErr">Email or password is incorrect.</div></div>
      ${up?'':`<label class="chk"><span class="check on" id="keep">${ic(I.check)}</span>Keep me signed in</label>`}
      <button class="btn pri lg" id="aSubmit" style="width:100%" ${up?'disabled':''}>${up?'Create account':'Sign in'}</button>
    </form>
    ${up?'<div class="legal">By continuing you agree to our <a href="#home">Terms</a> and <a href="#home">Privacy Policy</a>.</div>':''}
    <div class="switch">${up?'Already have an account? <a href="#login">Sign in</a>':'New here? <a href="#signup">Create an account</a>'}</div>
    <a class="btn ghost auth-home" href="#home">${ic(I.arrowl)}Back to Home</a>`;
  const pw=$('#fPw'),em=$('#fEmail');
  const valid=()=>{const e=/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(em.value.trim());if(!up)return e&&pw.value.length>0;
    const r8=pw.value.length>=8,rn=/\d/.test(pw.value);$('#r8').classList.toggle('ok',r8);$('#rn').classList.toggle('ok',rn);return e&&r8&&rn&&$('#fName').value.trim().length>1};
  b.oninput=()=>{const v=valid();if(up)$('#aSubmit').disabled=!v;$('#pErr').classList.add('hidden')};
  em.onblur=()=>$('#eErr').classList.toggle('hidden',!em.value||/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(em.value.trim()));
  $('#eye').onclick=()=>{pw.type=pw.type==='password'?'text':'password'};
  const k=$('#keep');if(k)k.parentElement.onclick=e=>{e.preventDefault();k.classList.toggle('on');k.innerHTML=k.classList.contains('on')?ic(I.check):''};
  if($('#forgot'))$('#forgot').onclick=e=>{e.preventDefault();go('forgot')};
  $('#gBtn').onclick=async()=>{const g=$('#gBtn');g.textContent='Connecting to Google…';await sleep(700);S.signed=true;if(!S.user.email)S.user.email='mightyasjed@gmail.com';save();go(S.onboarded?'new':'welcome')};
  $('#aForm').onsubmit=async e=>{e.preventDefault();if(!valid()){$('#eErr').classList.toggle('hidden',/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(em.value.trim()));if(!up)$('#pErr').classList.toggle('hidden',!!pw.value);return}
    const bt=$('#aSubmit');bt.disabled=true;bt.textContent=up?'Creating account…':'Signing in…';await sleep(600);
    S.user.email=em.value.trim();if(up){S.user.name=$('#fName').value.trim();pendingEmail=S.user.email;save();go('verify');return}
    S.signed=true;save();go(S.onboarded?(S.cur?'chat-'+S.cur:'new'):'welcome')};
  setTimeout(()=>(up?$('#fName'):em).focus(),30);
}

/* =====================================================================
   Onboarding
   ===================================================================== */
let onbStep=1,onbPurpose='Building a startup',onbPick=['athena','josh','andrew'];
const PURPOSE={Freelancing:['athena','zara','andrew'],Studying:['sana','mira','andrew'],'Building a startup':['athena','josh','andrew'],Writing:['zara','mira','andrew'],'Just curious':['athena','josh','andrew']};
function renderOnb(){
  const o=$('#onb');
  const top=`<div class="onb-top"><span class="wordmark" style="font-size:20px"><span class="seal">${esc(S.brand[0])}</span><span class="bname">${esc(S.brand)}</span></span><div class="prog"><span class="on"></span><span class="${onbStep>1?'on':''}"></span></div><button class="btn ghost" id="skip">Skip</button></div>`;
  if(onbStep===1){
    o.innerHTML=top+`<div class="onb-body"><h1>Welcome, ${esc(first())}.<br>What brings you here?</h1><p class="lede">We'll pick a starting council for you. You can change it anytime.</p>
      <div class="chips">${Object.keys(PURPOSE).map(p=>`<button class="chip ${p===onbPurpose?'on':''}" data-p="${p}">${p}</button>`).join('')}</div>
      <div class="onb-foot"><button class="btn pri lg" id="next">Continue</button></div></div>`;
    o.querySelector('.chips').onclick=e=>{const b=e.target.closest('[data-p]');if(!b)return;onbPurpose=b.dataset.p;onbPick=[...PURPOSE[onbPurpose]];$$('.chip').forEach(x=>x.classList.toggle('on',x===b))};
    $('#next').onclick=()=>{onbStep=2;renderOnb()};
  } else {
    const list=Object.values(S.agents);
    o.innerHTML=top+`<div class="onb-body"><h1>Pick your council.</h1><p class="lede">Three is a good start. The Moderator joins every chat to keep order.</p>
      <div class="cards">${list.map(a=>{const on=a.mod||onbPick.includes(a.id);return `<button class="acard ${on?'on':''} ${a.mod?'locked':''}" style="--ag:${agVar(a)}" data-a="${a.id}">${avatar(a,'md')}<span class="check ${on?'on':''}">${a.mod?ic(I.lock,'style="width:11px;height:11px"'):on?ic(I.check):''}</span>${a.id==='andrew'?'<span class="rec">Recommended</span>':''}<div class="nm">${esc(a.name)}</div><div class="rl">${esc(a.role)}</div><div class="bl">${esc(a.blurb)}</div></button>`}).join('')}</div>
      <div class="onb-foot"><span id="cnt">${onbPick.length} selected · ${planRules().name} includes ${planRules().maxCouncilAgents===Infinity?'unlimited':`up to ${planRules().maxCouncilAgents}`}</span><button class="btn pri lg" id="done">Start your first chat</button></div></div>`;
    o.querySelector('.cards').onclick=e=>{const b=e.target.closest('[data-a]');if(!b)return;const id=b.dataset.a;if(A(id).mod){toast('The Moderator is in every chat');return}
      if(!onbPick.includes(id)&&!canAddCouncilAgent(onbPick))return;
      onbPick=onbPick.includes(id)?onbPick.filter(x=>x!==id):[...onbPick,id];renderOnb()};
    $('#done').onclick=()=>{S.defaultRoster=['moderator',...onbPick];S.onboarded=true;S.purpose=onbPurpose;draft=null;save();go('new')};
  }
  $('#skip').onclick=()=>{S.onboarded=true;save();go('new')};
}

/* =====================================================================
   Sidebar
   ===================================================================== */
let subAgentsOpen=false;
function renderSide(animate){
  const h=(location.hash||'').slice(1);
  $$('.nav [data-go]').forEach(b=>b.classList.toggle('on',h===b.dataset.go||(b.dataset.go==='projects'&&h.startsWith('project-'))||(b.dataset.go==='agents'&&(h.startsWith('agent-')||h.startsWith('edit-')||h==='new-agent'))));
  $('.nav [data-go="admin"]')?.classList.toggle('hidden',!S.user.isAdmin);
  const sorted=[...S.chats].sort((a,b)=>b.updated-a.updated);
  const starred=sorted.filter(c=>c.starred);
  const row=c=>{const active=c.id===S.cur&&h.startsWith('chat-');
    const sub=active?`<div class="sub"><div><div class="sub-in">
      <button class="srow ${subAgentsOpen?'open':''}" data-sa>${ic(I.chev,'class="i chev"')}Agents ${stack(c.agents,4,'xs')}</button>
      <div class="alist ${subAgentsOpen?'open':''}"><div>${c.agents.map(id=>{const a=A(id);return a?`<button class="arow" data-prof="${id}">${avatar(a,'xs')}${esc(a.name)}${a.mod?ic(I.lock,'class="i lk"'):`<span class="r">${esc(a.role)}</span>`}</button>`:''}).join('')}
        <button class="arow add" data-addag>${ic(I.plus,'style="width:14px;height:14px;margin:0 2px"')}Add agent</button></div></div>
      <button class="srow" data-drawer="memory">${ic(I.mem,'style="width:13px;height:13px"')}Memory</button>
      <button class="srow" data-drawer="settings">${ic(I.gear,'style="width:13px;height:13px"')}Chat settings</button>
    </div></div></div>`:'';
    return `<div class="crow ${active&&!animate?'active':''}" data-c="${c.id}"><button class="nrow" data-open="${c.id}"><span class="t">${esc(c.title)}</span>${c._live?'<span class="live"></span>':''}<span class="ibtn more" data-cmore="${c.id}" role="button" aria-label="Chat options" style="width:24px;height:24px">${ic(I.more)}</span></button>${sub}</div>`};
  let out='';
  if(starred.length)out+=`<div class="slabel">Starred</div>`+starred.map(row).join('');
  out+=`<div class="slabel">Recents</div>`+(sorted.filter(c=>!c.starred).map(row).join('')||'<div style="padding:6px 10px;color:var(--ink-3);font-size:13px">No chats yet</div>');
  $('#sideList').innerHTML=out;
  if(animate){const el=$(`#sideList .crow[data-c="${S.cur}"]`);requestAnimationFrame(()=>requestAnimationFrame(()=>el&&el.classList.add('active')))}
}
$('#sideList').addEventListener('click',e=>{
  const more=e.target.closest('[data-cmore]');if(more){e.stopPropagation();chatMenu(more,more.dataset.cmore);return}
  const o=e.target.closest('[data-open]');if(o){if(o.dataset.open===S.cur&&location.hash==='#chat-'+S.cur){o.parentElement.classList.toggle('active');return}subAgentsOpen=false;go('chat-'+o.dataset.open);return}
  if(e.target.closest('[data-sa]')){subAgentsOpen=!subAgentsOpen;const b=e.target.closest('[data-sa]');b.classList.toggle('open',subAgentsOpen);b.nextElementSibling.classList.toggle('open',subAgentsOpen);return}
  const p=e.target.closest('[data-prof]');if(p){go('agent-'+p.dataset.prof);return}
  if(e.target.closest('[data-addag]')){agentPicker(e.target.closest('[data-addag]'));return}
  const d=e.target.closest('[data-drawer]');if(d){openDrawer(d.dataset.drawer);return}
});
$$('.nav [data-go]').forEach(b=>b.onclick=()=>go(b.dataset.go));
$('#newChatBtn').onclick=()=>{draft=null;go('new')};
$('#searchBtn').onclick=openSearch;
$('#collapseBtn').onclick=()=>{$('#app').classList.toggle('collapsed');renderChatHeader()};
$('#mscrim').onclick=()=>$('#app').classList.remove('navopen');
$('#brandBtn').onclick=e=>{const b=e.currentTarget;openPop(b,`<div class="ph">Product name — try one</div>${NAMES.map(n=>`<button class="opt" data-nm="${n[0]}"><span style="min-width:0"><b style="font-weight:600;font-family:var(--serif);font-size:16px">${n[0]}</b><span class="desc">${esc(n[1])}</span></span>${n[0]===S.brand?`<span class="r">${ic(I.check)}</span>`:''}</button>`).join('')}`,{w:300}).onclick=ev=>{const o=ev.target.closest('[data-nm]');if(o){setBrand(o.dataset.nm);closePop();toast('Now called '+o.dataset.nm)}}};
function planRules(){
  const plan=String(S.user.plan||'Free').toLowerCase();
  return plan==='ultra'?{name:'Ultra',dailyLimit:0,maxCouncilAgents:Infinity,maxDebateRounds:5}
    :plan==='pro'?{name:'Pro',dailyLimit:1000,maxCouncilAgents:Infinity,maxDebateRounds:5}
      :{name:'Free',dailyLimit:25,maxCouncilAgents:3,maxDebateRounds:2};
}
function councilAgentCount(ids){return ids.filter(id=>!A(id)?.mod).length}
function canAddCouncilAgent(ids){
  const limit=planRules().maxCouncilAgents;
  if(councilAgentCount(ids)<limit)return true;
  toast(`${planRules().name} allows ${limit} agents plus the Moderator. Upgrade the plan to add more.`);
  return false;
}
function renderUser(){
  const n=S.user.name?.trim()||'User',usage=S.user.usage,plan=planRules();
  $('#uName').textContent=n;
  $('#uAv').textContent=n.split(/\s+/).map(x=>x[0]).join('').slice(0,2).toUpperCase();
  $('#uPlan').textContent=usage
    ? `${plan.name} · ${usage.usedToday}/${usage.dailyLimit||'∞'} replies today`
    : `${plan.name} plan`;
}
async function adminRequest(url,method='GET',body=null){
  const res=await fetch(url,{
    method,
    headers:body?{'Content-Type':'application/json'}:undefined,
    body:body?JSON.stringify(body):undefined
  });
  if(res.status===401){location.replace('#login');location.reload();throw new Error('Your session ended. Sign in again.')}
  if(res.status===403){S.user.isAdmin=false;renderSide();go('new');throw new Error('Admin access is not available for this account.')}
  if(!res.ok){
    const data=await res.json().catch(()=>({}));
    throw new Error(data.message||`Admin request failed (${res.status}).`);
  }
  return res.status===204?null:res.json();
}
async function billingRequest(url,method='GET',body=null){
  const res=await fetch(url,{method,body});
  if(res.status===401){location.replace('#login');location.reload();throw new Error('Your session ended. Sign in again.')}
  if(!res.ok){
    const data=await res.json().catch(()=>({}));
    throw new Error(data.message||`Billing request failed (${res.status}).`);
  }
  return res.status===204?null:res.json();
}
async function renderBilling(){
  const m=$('#main');
  m.innerHTML=pageTop('Plan & billing')+`<div class="page billing-page"><div class="pg"><div class="pg-h"><div><h1>Plan & billing</h1><p>Choose a plan, make a manual bank payment, then submit its screenshot for review.</p></div></div><div class="admin-error">Loading billing details…</div></div></div>`;
  try{
    const billing=await billingRequest('/api/billing');
    S.user.plan=billing.usage.plan;S.user.usage=billing.usage;renderUser();save();
    const pending=billing.requests.find(r=>r.status==='Pending');
    m.innerHTML=pageTop('Plan & billing')+`<div class="page billing-page"><div class="pg">
      <div class="pg-h"><div><h1>Plan & billing</h1><p>Your current plan is <strong>${esc(billing.usage.plan)}</strong>. Paid plans are activated after an admin reviews your payment screenshot.</p></div></div>
      <div class="billing-layout">
        <section class="billing-card">
          <h2>Request a plan</h2><p class="billing-copy">Send the payment to the account shown, then attach the transaction screenshot below.</p>
          <form id="billingForm">
            <div class="field"><label class="label" for="billingPlan">Choose a plan</label><select class="input" id="billingPlan" name="plan"><option value="Pro">Pro · Rs 2,250 / month</option><option value="Ultra">Ultra · Rs 6,750 / month</option></select></div>
            <div class="field"><label class="label" for="billingReference">Transaction reference <span class="r">(optional)</span></label><input class="input" id="billingReference" name="transactionReference" maxlength="100" placeholder="Reference or transaction ID"></div>
            <div class="field"><label class="label" for="billingEvidence">Payment screenshot</label><input class="input billing-file" id="billingEvidence" name="evidence" type="file" accept="image/png,image/jpeg,image/webp" required><div class="hint">PNG, JPEG or WebP · maximum 5 MB</div></div>
            ${pending?`<div class="billing-pending"><strong>Payment request pending</strong><span>Your ${esc(pending.planName)} request was submitted ${new Date(pending.createdAt).toLocaleString()}. Wait for admin review before submitting another.</span></div>`:`<button class="btn pri" id="billingSubmit" type="submit">Submit payment for review</button>`}
          </form>
        </section>
        <aside class="billing-instructions"><div class="eyebrow">Payment details</div><h2>${esc(billing.paymentMethod)}</h2><p>Transfer your selected plan's monthly amount to this bank account:</p><div class="billing-account">${esc(billing.bankAccountNumber)}</div><p>Keep the transaction screenshot. Your plan stays unchanged until the payment is approved.</p></aside>
      </div>
      <section class="billing-history"><h2>Payment requests</h2>
        ${billing.requests.length?billing.requests.map(r=>`<div class="billing-request"><div><strong>${esc(r.planName)} · ${esc(r.status)}</strong><span>${new Date(r.createdAt).toLocaleString()}${r.transactionReference?` · Ref: ${esc(r.transactionReference)}`:''}</span>${r.adminNote?`<small>${esc(r.adminNote)}</small>`:''}</div><span class="admin-status ${r.status==='Approved'?'active':r.status==='Pending'?'pending':'suspended'}">${esc(r.status)}</span></div>`).join(''):'<p class="billing-copy">No payment requests yet.</p>'}
      </section>
    </div></div>`;
    m.onsubmit=async e=>{
      if(e.target.id!=='billingForm')return;
      e.preventDefault();
      const file=$('#billingEvidence').files[0];
      if(!file)return toast('Choose your payment screenshot first.');
      if(file.size>5*1024*1024)return toast('The screenshot must be 5 MB or smaller.');
      const button=$('#billingSubmit');button.disabled=true;button.textContent='Submitting…';
      try{
        const form=new FormData(e.target);
        await billingRequest('/api/billing/requests','POST',form);
        toast('Payment screenshot sent for review');await renderBilling();
      }catch(error){toast(error.message);button.disabled=false;button.textContent='Submit payment for review'}
    };
  }catch(error){
    m.innerHTML=pageTop('Plan & billing')+`<div class="page billing-page"><div class="pg"><h1>Plan & billing</h1><div class="admin-error">${esc(error.message||'Could not load billing details.')}</div></div></div>`;
  }
}
async function renderAdmin(tab='users',search=''){
  renderSide();
  const m=$('#main');
  m.innerHTML=pageTop('Admin')+`<div class="page admin-page"><div class="pg"><div class="pg-h"><div><h1>Admin</h1><p>Manage accounts, plans, usage and server AI providers.</p></div></div><div class="admin-error">Loading admin data…</div></div>`;
  try{
    const summary=await adminRequest('/api/admin/summary');
    let content='';
    if(tab==='users'){
      const users=await adminRequest('/api/admin/users?q='+encodeURIComponent(search));
      content=`<form class="admin-search" id="adminSearch"><input class="input" id="adminSearchText" value="${esc(search)}" placeholder="Search name or email"><button class="btn" type="submit">${ic(I.search)}Search</button></form>
        <div class="admin-table-wrap"><table class="admin-table"><thead><tr><th>User</th><th>Plan</th><th>AI replies today</th><th>Joined / last login</th><th>Status</th><th>Actions</th></tr></thead><tbody>
        ${users.map(u=>`<tr><td><strong>${esc(u.fullName)}</strong><small>${esc(u.email)}</small></td>
          <td><select class="input admin-plan" data-plan="${u.userId}">${['Free','Pro','Ultra'].map(p=>`<option ${p===u.plan?'selected':''}>${p}</option>`).join('')}</select></td>
          <td>${u.usedToday} / ${u.dailyLimit||'∞'}</td>
          <td>${new Date(u.createdAt).toLocaleDateString()}<small>Last login: ${u.lastLoginAt?new Date(u.lastLoginAt).toLocaleString():'Never'}</small></td>
          <td><span class="admin-status ${u.isSuspended?'suspended':'active'}">${u.isSuspended?'Suspended':'Active'}</span></td>
          <td class="admin-actions"><button class="btn" data-save-plan="${u.userId}">Save plan</button><button class="btn ${u.isSuspended?'':'danger'}" data-suspend="${u.userId}" data-value="${!u.isSuspended}">${u.isSuspended?'Reactivate':'Suspend'}</button></td></tr>`).join('')}
        ${users.length?'':'<tr><td colspan="6" class="admin-empty">No matching users.</td></tr>'}</tbody></table></div>`;
    }else if(tab==='billing'){
      const requests=await adminRequest('/api/admin/billing/requests');
      content=`<div class="admin-section-head"><div><h2>Pending payment requests</h2><p>Inspect each screenshot before approving or rejecting the requested plan.</p></div></div>
        <div class="admin-table-wrap"><table class="admin-table"><thead><tr><th>User</th><th>Plan</th><th>Transaction reference</th><th>Submitted</th><th>Evidence</th><th>Decision</th></tr></thead><tbody>
        ${requests.map(r=>`<tr><td><strong>${esc(r.fullName)}</strong><small>${esc(r.email)}</small></td><td>${esc(r.planName)}</td><td>${esc(r.transactionReference||'—')}</td><td>${new Date(r.createdAt).toLocaleString()}</td>
          <td><button class="btn" data-evidence="${r.requestId}">View screenshot</button></td>
          <td class="admin-actions"><button class="btn pri" data-review="${r.requestId}" data-approved="true">Approve</button><button class="btn danger" data-review="${r.requestId}" data-approved="false">Reject</button></td></tr>`).join('')}
        ${requests.length?'':'<tr><td colspan="6" class="admin-empty">No payment requests waiting for review.</td></tr>'}</tbody></table></div>`;
    }else if(tab==='blocked'){
      const users=await adminRequest('/api/admin/blocked-users');
      content=`<div class="admin-section-head"><div><h2>Blocked users</h2><p>Review accounts blocked after 13 incorrect password attempts.</p></div></div>
        <div class="admin-table-wrap"><table class="admin-table"><thead><tr><th>User</th><th>Failed attempts</th><th>Status</th><th>Decision</th></tr></thead><tbody>
        ${users.map(u=>`<tr><td><strong>${esc(u.fullName)}</strong><small>${esc(u.email)}</small></td><td>${u.failedLoginAttempts}</td><td><span class="admin-status suspended">Blocked</span></td>
          <td class="admin-actions"><button class="btn pri" data-lockout-review="${u.userId}" data-approved="true">${ic(I.check)}Approve &amp; unblock</button><button class="btn danger" data-lockout-review="${u.userId}" data-approved="false">${ic(I.x)}Keep blocked</button></td></tr>`).join('')}
        ${users.length?'':'<tr><td colspan="4" class="admin-empty">No accounts are waiting for review.</td></tr>'}</tbody></table></div>`;
    }else if(tab==='usage'){
      const usage=await adminRequest('/api/admin/usage?days=30');
      content=`<div class="admin-section-head"><div><h2>AI provider calls</h2><p>Latest 200 provider attempts, including fallback attempts.</p></div></div>
        <div class="admin-table-wrap"><table class="admin-table"><thead><tr><th>User</th><th>Provider / model</th><th>Tier</th><th>Result</th><th>Duration</th><th>Time (UTC)</th></tr></thead><tbody>
        ${usage.map(u=>`<tr><td>${esc(u.email)}</td><td>${esc(u.provider)}<small>${esc(u.model)}</small></td><td>${esc(u.tier)}</td><td><span class="admin-status ${u.succeeded?'active':'suspended'}">${u.succeeded?'Succeeded':'Failed'}</span></td><td>${u.durationMs} ms</td><td>${new Date(u.calledAt).toLocaleString()}</td></tr>`).join('')}
        ${usage.length?'':'<tr><td colspan="6" class="admin-empty">No AI calls in this period.</td></tr>'}</tbody></table></div>`;
    }else if(tab==='keys'){
      const providers=await adminRequest('/api/admin/providers');
      content=`<div class="admin-section-head"><div><h2>AI provider keys</h2><p>Keys are encrypted at rest. The server never returns saved key values.</p></div></div>
        <div class="admin-provider-grid">${providers.map(p=>`<section class="admin-provider"><div class="admin-provider-head"><h3>${esc(p.provider)}</h3><span class="admin-status ${p.configured?'active':'suspended'}">${p.configured?`Configured${p.keyCount?` (${p.keyCount} keys)`:' (server key)'}`:'Not configured'}</span></div>
          <div class="admin-provider-keys">${p.keys.length?p.keys.map((key,index)=>`<div class="admin-provider-key"><span>Key #${index+1}: ${esc(key.maskedPreview)}</span><button class="btn danger" data-remove-key="${key.keyId}" data-provider="${esc(p.provider)}">Remove</button></div>`).join(''):'<p>No admin-saved keys.</p>'}</div>
          <label class="label" for="key-${esc(p.provider)}">Add one API key</label><input class="input" type="password" id="key-${esc(p.provider)}" autocomplete="new-password" placeholder="Paste one API key to add...">
          <div class="admin-actions"><button class="btn pri" data-save-key="${esc(p.provider)}">Add Key</button><button class="btn danger" data-clear-key="${esc(p.provider)}" ${p.keyCount?'':'disabled'}>Clear all keys</button></div>
          <div class="hint">Keys are tried in rotation. Clearing removes admin-saved keys; the server's app-settings key remains available as a fallback.</div></section>`).join('')}</div>
        <div class="hint admin-key-note">Provider keys apply to everyone using this server. They are never exposed to regular users.</div>`;
    }else{
      const audit=await adminRequest('/api/admin/audit');
      content=`<div class="admin-section-head"><div><h2>Admin activity</h2><p>Recent plan, account and provider-key changes.</p></div></div>
        <div class="admin-table-wrap"><table class="admin-table"><thead><tr><th>Time (UTC)</th><th>Admin</th><th>Action</th><th>Target</th><th>Details</th></tr></thead><tbody>
        ${audit.map(a=>`<tr><td>${new Date(a.createdAt).toLocaleString()}</td><td>${esc(a.actorEmail)}</td><td>${esc(a.action)}</td><td>${esc(a.targetEmail||'—')}</td><td>${esc(a.details||'—')}</td></tr>`).join('')}
        ${audit.length?'':'<tr><td colspan="5" class="admin-empty">No admin activity yet.</td></tr>'}</tbody></table></div>`;
    }

    m.innerHTML=pageTop('Admin')+`<div class="page admin-page">
      <div class="pg"><div class="pg-h"><div><h1>Admin</h1><p>Signed in as ${esc(S.user.email)}. Manual payment requests are reviewed here; user deletion is disabled.</p></div></div>
      <div class="admin-stats">
        <div class="admin-stat"><span>Users</span><strong>${summary.users}</strong></div>
        <div class="admin-stat"><span>Active</span><strong>${summary.activeUsers}</strong></div>
        <div class="admin-stat"><span>Suspended</span><strong>${summary.suspendedUsers}</strong></div>
        <div class="admin-stat"><span>Sign-ups today</span><strong>${summary.signupsToday}</strong></div>
        <div class="admin-stat"><span>AI requests today</span><strong>${summary.aiRequestsToday}</strong></div>
      </div>
      <div class="admin-tabs">${[['users','Users'],['blocked','Blocked users'],['billing','Payments'],['usage','Usage'],['keys','AI keys'],['audit','Audit log']].map(([key,label])=>`<button class="btn ${tab===key?'pri':''}" data-admin-tab="${key}">${label}</button>`).join('')}</div>
      <section class="admin-panel">${content}</section></div></div>`;

    m.onclick=async e=>{
      const tabButton=e.target.closest('[data-admin-tab]');
      if(tabButton)return renderAdmin(tabButton.dataset.adminTab,search);
      const evidenceButton=e.target.closest('[data-evidence]');
      if(evidenceButton){
        const imageModal=modal(`<div class="mh"><h2>Payment screenshot</h2><p>Review the evidence before deciding.</p></div><img class="billing-evidence-preview" src="/api/admin/billing/requests/${evidenceButton.dataset.evidence}/evidence" alt="Uploaded payment screenshot"><div class="mf"><button class="btn" data-close-evidence>Close</button></div>`,'evidence-modal');
        imageModal.querySelector('[data-close-evidence]').onclick=closeModal;
        return;
      }
      const reviewButton=e.target.closest('[data-review]');
      if(reviewButton){
        const requestId=reviewButton.dataset.review,approved=reviewButton.dataset.approved==='true';
        const note=approved?null:prompt('Optional reason for rejecting this payment screenshot:');
        if(!approved&&note===null)return;
        try{
          await adminRequest(`/api/admin/billing/requests/${requestId}`,'PUT',{approved,note});
          toast(approved?'Payment approved and plan activated':'Payment request rejected');
          await renderAdmin('billing',search);
        }catch(error){toast(error.message)}
        return;
      }
      const lockoutButton=e.target.closest('[data-lockout-review]');
      if(lockoutButton){
        const userId=lockoutButton.dataset.lockoutReview,approved=lockoutButton.dataset.approved==='true';
        try{
          await adminRequest(`/api/admin/blocked-users/${userId}`,'PUT',{approved});
          toast(approved?'Account approved and unblocked':'Account remains blocked');
          await renderAdmin('blocked',search);
        }catch(error){toast(error.message)}
        return;
      }
      const planButton=e.target.closest('[data-save-plan]');
      if(planButton){
        const userId=planButton.dataset.savePlan;
        const plan=m.querySelector(`[data-plan="${userId}"]`).value;
        try{await adminRequest(`/api/admin/users/${userId}/plan`,'PUT',{plan});toast('User plan updated');await renderAdmin('users',search)}
        catch(error){toast(error.message)}
        return;
      }
      const suspendButton=e.target.closest('[data-suspend]');
      if(suspendButton){
        const userId=suspendButton.dataset.suspend,suspended=suspendButton.dataset.value==='true';
        try{await adminRequest(`/api/admin/users/${userId}/suspension`,'PUT',{suspended});toast(suspended?'User suspended':'User reactivated');await renderAdmin('users',search)}
        catch(error){toast(error.message)}
        return;
      }
      const saveKey=e.target.closest('[data-save-key]');
      if(saveKey){
        const provider=saveKey.dataset.saveKey,key=$(`#key-${provider}`).value;
        if(!key)return toast('Enter one API key.');
        if(/[\s,]/.test(key))return toast('Enter one key only; spaces, commas and newlines are not allowed.');
        try{await adminRequest(`/api/admin/providers/${encodeURIComponent(provider)}`,'PUT',{apiKey:key});toast(`${provider} key saved`);await renderAdmin('keys')}
        catch(error){toast(error.message)}
        return;
      }
      const removeKey=e.target.closest('[data-remove-key]');
      if(removeKey){
        const provider=removeKey.dataset.provider,keyId=removeKey.dataset.removeKey;
        if(!confirm(`Remove ${provider} key #${keyId}?`))return;
        try{await adminRequest(`/api/admin/providers/${encodeURIComponent(provider)}/${keyId}`,'DELETE');toast(`${provider} key removed`);await renderAdmin('keys')}
        catch(error){toast(error.message)}
        return;
      }
      const clearKey=e.target.closest('[data-clear-key]');
      if(clearKey){
        const provider=clearKey.dataset.clearKey;
        if(!confirm(`Clear all saved ${provider} keys?`))return;
        try{await adminRequest(`/api/admin/providers/${encodeURIComponent(provider)}`,'DELETE');toast(`${provider} keys cleared`);await renderAdmin('keys')}
        catch(error){toast(error.message)}
      }
    };
    const searchForm=$('#adminSearch');
    if(searchForm)searchForm.onsubmit=e=>{e.preventDefault();renderAdmin('users',$('#adminSearchText').value.trim())};
  }catch(error){
    m.innerHTML=pageTop('Admin')+`<div class="page admin-page"><div class="pg"><h1>Admin</h1><div class="admin-error">${esc(error.message||'Could not load admin data.')}</div></div></div>`;
  }
}
$('#userBtn').onclick=e=>{const b=e.currentTarget;openPop(b,`<div class="ph">${esc(S.user.email||S.user.name||'User')}</div>
  <button class="opt" data-u="billing">${ic(I.bolt)}Plan & billing</button>
  <button class="opt" data-u="settings">${ic(I.gear)}Settings</button>
  <button class="opt" data-u="theme">${ic(S.theme==='dark'?I.sun:I.moon)}${S.theme==='dark'?'Light mode':'Dark mode'}</button>
  <button class="opt" data-u="home">${ic(I.eye)}View the home page</button>
  <div class="sep"></div><button class="opt" data-u="out">${ic(I.out)}Log out</button>`,{w:240,up:true}).onclick=ev=>{const o=ev.target.closest('[data-u]');if(!o)return;closePop();
  const u=o.dataset.u;if(u==='billing')go('billing');if(u==='settings')openSettings();if(u==='theme')toggleTheme();if(u==='home')go('home');if(u==='out'){S.signed=false;save();go('home')}}};
function chatMenu(anchor,id){const c=chatById(id);openPop(anchor,`<button class="opt" data-m="star">${ic(I.star)}${c.starred?'Unstar':'Star'}</button><button class="opt" data-m="rename">${ic(I.edit)}Rename</button><button class="opt" data-m="move">${ic(I.folder)}Move to project</button><div class="sep"></div><button class="opt danger" data-m="del">${ic(I.trash)}Delete</button>`,{w:200}).onclick=ev=>{
  const o=ev.target.closest('[data-m]');if(!o)return;const m=o.dataset.m;closePop();
  if(m==='star'){c.starred=!c.starred;save();renderSide()}
  if(m==='rename'){if(S.cur!==id)go('chat-'+id);setTimeout(startRename,60)}
  if(m==='move'){openPop(anchor,`<div class="ph">Move to</div>${S.projects.map(p=>`<button class="opt" data-p="${p.id}">${ic(I.folder)}${esc(p.name)}${c.project===p.id?`<span class="r">${ic(I.check)}</span>`:''}</button>`).join('')}<div class="sep"></div><button class="opt" data-p="">No project</button>`,{w:220}).onclick=ev2=>{const b=ev2.target.closest('[data-p]');if(!b)return;c.project=b.dataset.p||null;save();closePop();renderSide();if(S.cur===id)renderChatHeader();toast(c.project?'Moved to '+projById(c.project).name:'Removed from project')}}
  if(m==='del'){modal(`<div class="mh"><h2>Delete this chat?</h2><p>“${esc(c.title)}” and its memory will be removed. This can't be undone.</p></div><div class="mf"><button class="btn" data-x>Cancel</button><button class="btn pri" style="background:var(--oxblood);border-color:var(--oxblood)" data-del>Delete</button></div>`).onclick=ev=>{if(ev.target.closest('[data-x]'))closeModal();if(ev.target.closest('[data-del]')){S.chats=S.chats.filter(x=>x.id!==id);if(S.cur===id)S.cur=null;save();closeModal();renderSide();if(!S.cur)go('new');toast('Chat deleted')}}}
}}

/* =====================================================================
   Chat view
   ===================================================================== */
let busy=false,busyAgent=null,abortCtl=null,stopFlag=false,attach=[];
function chatData(){return S.cur?cur():draft}
function renderChatView(){
  const m=$('#main');
  m.innerHTML=`<div class="ptop" id="ctop"></div><div class="chatwrap"><div class="scroll" id="scroll"><div id="col"></div></div>
    <div class="dock" id="dock"><div class="dock-in"><div class="pop mpop" id="mpop"></div>
      <div class="composer"><div class="cfiles" id="cfiles"></div><textarea class="inp" id="inp" rows="1" placeholder="Ask the room…"></textarea>
      <div class="cbar"><button class="ibtn" id="attBtn" title="Attach files">${ic(I.clip)}</button><button class="modebtn" id="modeBtn"></button>
        <button class="ibtn mic hidden" id="micBtn" title="Dictate">${ic(I.mic)}</button><button class="send" id="sendBtn" aria-label="Send">${ic(I.send)}</button></div></div>
      <div class="chint" id="chint"></div></div></div></div><div class="drawer" id="drawer"></div>`;
  renderSide(true);renderChatHeader();renderTranscript();renderAttach();setMode();updateMic();wireComposer();
  if(innerWidth>900)setTimeout(()=>$('#inp')?.focus(),40);
}
function renderChatHeader(){
  const t=$('#ctop');if(!t)return;const c=chatData();const p=c.project?projById(c.project):null;const collapsed=$('#app').classList.contains('collapsed');
  t.innerHTML=`<button class="ibtn mob" id="mnav">${ic(I.menu)}</button>${collapsed?`<button class="ibtn" id="expandBtn" title="Show sidebar">${ic('<rect x="3" y="4" width="18" height="16" rx="3"/><path d="M9 4v16"/>')}</button>`:''}
    <div class="crumb">${p?`<a class="p" href="#project-${p.id}">${esc(p.name)}</a><span class="sl" style="color:var(--ink-4)">/</span>`:''}${S.cur?`<span class="t" id="ctitle" title="Rename">${esc(c.title)}</span>`:'<span class="t" style="cursor:default;color:var(--ink-3);font-weight:400">New chat</span>'}</div>
    <div class="right">${TTS&&S.cur?`<button class="ibtn" id="listenBtn" title="Listen to the room">${ic(ttsSpeaking?I.stop:I.speaker)}</button>`:''}
      <button class="rbtn" id="rosterBtn" title="Agents in this chat">${stack(c.agents,5,'sm')}<span class="lbl">${c.agents.length-1} agents</span></button>
      ${S.cur?`<button class="ibtn" id="cmenu" title="Chat options">${ic(I.more)}</button>`:''}</div>`;
  $('#mnav').onclick=()=>$('#app').classList.add('navopen');
  if($('#expandBtn'))$('#expandBtn').onclick=()=>{$('#app').classList.remove('collapsed');renderChatHeader()};
  if($('#ctitle'))$('#ctitle').onclick=startRename;
  $('#rosterBtn').onclick=e=>agentPicker(e.currentTarget,true);
  if($('#cmenu'))$('#cmenu').onclick=e=>{const b=e.currentTarget;openPop(b,`<button class="opt" data-k="memory">${ic(I.mem)}Memory</button><button class="opt" data-k="settings">${ic(I.gear)}Chat settings</button><button class="opt" data-k="star">${ic(I.star)}${c.starred?'Unstar':'Star'}</button>${TTS?`<button class="opt" data-k="listen">${ic(I.speaker)}Listen to the last round</button>`:''}<div class="sep"></div><button class="opt danger" data-k="del">${ic(I.trash)}Delete chat</button>`,{w:220,alignRight:true}).onclick=ev=>{const o=ev.target.closest('[data-k]');if(!o)return;closePop();const k=o.dataset.k;
    if(k==='memory'||k==='settings')openDrawer(k);if(k==='star'){c.starred=!c.starred;save();renderSide()}if(k==='listen')listenRoom();if(k==='del')chatMenuDelete(c)}};
  if($('#listenBtn'))$('#listenBtn').onclick=()=>ttsSpeaking?TTS.stop():listenRoom();
}
function chatMenuDelete(c){
  modal(`<div class="mh"><h2>Delete this chat?</h2><p>“${esc(c.title)}” and its memory will be removed. This can't be undone.</p></div><div class="mf"><button class="btn" data-x>Cancel</button><button class="btn pri" style="background:var(--oxblood);border-color:var(--oxblood)" data-del>Delete</button></div>`).onclick=ev=>{if(ev.target.closest('[data-x]'))closeModal();if(ev.target.closest('[data-del]')){S.chats=S.chats.filter(x=>x.id!==c.id);S.cur=null;save();closeModal();go('new');toast('Chat deleted')}}}
function startRename(){const t=$('#ctitle');if(!t)return;const c=cur();const inp=document.createElement('input');inp.className='t';inp.value=c.title;t.replaceWith(inp);inp.focus();inp.select();
  const done=()=>{c.title=inp.value.trim()||c.title;save();renderChatHeader();renderSide()};inp.onblur=done;inp.onkeydown=e=>{if(e.key==='Enter')inp.blur();if(e.key==='Escape'){inp.value=c.title;inp.blur()}}}
function updateListen(){const b=$('#listenBtn');if(b)b.innerHTML=ic(ttsSpeaking?I.stop:I.speaker)}

/* transcript */
function emptyHTML(){
  const c=chatData();const p=c.project?projById(c.project):null;
  const sug=S.purpose==='Studying'?['Explain database normalisation like I\'m new to it','Quiz me on OOP pillars','Plan my week before midterms']:S.purpose==='Freelancing'?['Should I raise my rates?','Review my Upwork profile headline','How do I handle a client who wants free revisions?']:['Should we build a mobile app first or desktop first?','Is "Legatus" a good product name?','Plan the 6-minute viva demo'];
  return `<div class="empty"><h1>${greeting()}, ${esc(first())}.</h1><p class="lede">${p?`New chat in <b style="font-weight:500">${esc(p.name)}</b>. `:''}Who's in the room?</p>
    <div class="roster">${Object.values(S.agents).map(a=>{const on=c.agents.includes(a.id);return `<button class="rchip ${on?'on':'off'} ${a.mod?'mod':''}" style="--ag:${agVar(a)}" data-pick="${a.id}">${avatar(a,'sm')}${esc(a.name)}</button>`}).join('')}<button class="rchip" data-newag style="padding-left:12px">${ic(I.plus,'style="width:14px;height:14px"')}New agent</button></div>
    <div class="sugg">${sug.map(s=>`<button data-s="${esc(s)}">${esc(s)}<span class="m">Debate ›</span></button>`).join('')}</div></div>`;
}
function relLabel(r){return r==='pushes_back'?'pushes back':r==='builds_on'?'builds on':''}
function msgHTML(m){
  switch(m.type){
  case 'user':return `<div class="msg me" data-mid="${m.id}">${m.files&&m.files.length?`<div class="files">${m.files.map(fileChip).join('')}</div>`:''}<div class="bub">${mentionHTML(m.text)}</div></div>`;
  case 'note':return `<div class="note" data-mid="${m.id}"><span class="who">Moderator</span><span>${esc(m.text)}</span></div>`;
  case 'sys':return `<div class="sys ${m.err?'err':''}" data-mid="${m.id}">${esc(m.text)}${m.action?`<button data-sysact="${m.action}">${esc(m.actionLabel)}</button>`:''}</div>`;
  case 'agent':{const a=A(m.agent)||{name:'Removed agent',color:'ink',mark:'dot',role:''};const r=m.replyTo?A(m.replyTo):null;
    return `<div class="msg turn" data-mid="${m.id}" style="--ag:${agVar(a)}">${avatar(a,'')}<div style="min-width:0"><div class="hd"><span class="nm" title="${esc(a.role)}${m.provider?' · via '+esc(m.provider):''}">${esc(a.name)}</span>${r?`<span class="re" data-jump="${m.replyTo}">↳ <b>${esc(r.name)}</b>${m.rel?`<span class="tag ${m.rel==='pushes_back'?'disagree':'agree'}">${relLabel(m.rel)}</span>`:''}</span>`:''}<span class="tm">${fmtT(m.time)}</span></div>
      <div class="body">${m._live?'':md(m.text)}</div>
      <div class="acts"><button class="act" data-reply="${m.agent}">${ic(I.reply)}Reply</button>${TTS?`<button class="act" data-say>${ic(I.speaker)}Listen</button>`:''}<button class="act" data-copy>${ic(I.copy)}Copy</button><button class="act" data-remember>${ic(I.pin)}Remember</button></div></div></div>`}
  case 'verdict':{const ag=m.votes.filter(v=>v.stance==='agree').length;
    return `<div class="verdict" data-mid="${m.id}"><div class="k">Verdict · Moderator</div><h3>${esc(m.title)}</h3>
      <div class="split">${m.votes.map(v=>`<span class="${v.stance==='disagree'?'no':''}" style="${v.stance==='conditional'?'background:var(--brass)':''}"></span>`).join('')}</div>
      <div class="cons">${esc(m.summary||`${ag} of ${m.votes.length} agree`)}</div>
      <details ${m._fresh?'open':''}><summary>${ic(I.chev,'style="width:12px;height:12px;transition:transform .16s"')}Positions</summary>${m.votes.map(v=>{const a=A(v.agent);if(!a)return '';return `<div class="pos" style="--ag:${agVar(a)}">${avatar(a,'xs')}<span class="n">${esc(a.name)} <span class="tag ${v.stance}">${v.stance==='agree'?'Agrees':v.stance==='disagree'?'Disagrees':'With conditions'}</span></span><span class="w">${esc(v.why)}</span></div>`}).join('')}</details>
      <div class="recl">Recommendation</div><div class="rec">${esc(m.rec)}</div>
      <div class="va"><button class="btn pri" data-again>Another round</button><button class="btn" data-copyv>Copy verdict</button>${TTS?`<button class="btn ghost" data-sayv>${ic(I.speaker)}Listen</button>`:''}</div></div>`}
  case 'perm':{const a=A(m.agent);return `<div class="perm" data-mid="${m.id}"><div class="k">${ic(I.monitor,'style="width:13px;height:13px"')}Desktop control · needs your permission</div><h4>${esc(a.name)} wants to ${esc(m.action)}</h4><p>${esc(m.why)}</p><code>${esc(m.cmd)}</code>
    <div class="pa">${m.state?`<span class="tag ${m.state==='deny'?'disagree':'agree'}">${m.state==='deny'?'Denied':m.state==='always'?'Allowed for this chat':'Allowed once'} · logged</span>`:`<button class="btn pri" data-perm="once">Allow once</button><button class="btn" data-perm="always">Allow for this chat</button><button class="btn ghost danger" data-perm="deny">Deny</button>`}</div></div>`}
  }return '';
}
function fileChip(f,i,removable){const ext=(f.name.split('.').pop()||'').toUpperCase().slice(0,4);return `<span class="fchip"><span class="fx">${f.url?`<img src="${f.url}" alt="">`:esc(ext)}</span><span style="min-width:0"><div class="fn">${esc(f.name)}</div><div class="fs">${f.size}${f.text?'':f.kind==='image'?' · image':' · not readable'}</div></span>${removable?`<button class="x" data-rmf="${i}" aria-label="Remove">${ic(I.x,'style="width:13px;height:13px"')}</button>`:''}</span>`}
function renderTranscript(){
  const col=$('#col');if(!col)return;const c=chatData();
  if(!S.cur||!c.messages||!c.messages.length){col.innerHTML=emptyHTML();return}
  let h='<div class="col">',i=0;const ms=c.messages;
  while(i<ms.length){const m=ms[i];
    if(m.group){const g=m.group;let j=i;const grp=[];while(j<ms.length&&ms[j].group===g){grp.push(ms[j]);j++}
      const st=c.groups[g]||{open:true};const names=[...new Set(grp.filter(x=>x.type==='agent').map(x=>A(x.agent)?.name).filter(Boolean))];
      h+=`<div class="dgrp ${st.open?'open':''}" data-g="${g}">${st.settled?`<button class="dsum" data-tg="${g}">${stack(grp.filter(x=>x.type==='agent').map(x=>x.agent).filter((v,k,a)=>a.indexOf(v)===k),4,'xs')}<span>${names.length} agents debated · ${grp.length} turns</span>${ic(I.chev,'class="i chev"')}</button>`:''}<div class="dbody">${grp.map(msgHTML).join('')}</div></div>`;i=j;continue}
    h+=msgHTML(m);i++}
  col.innerHTML=h+'</div>';const s=$('#scroll');s.scrollTop=s.scrollHeight;
}
function appendMsg(c,m){
  c.messages.push(m);c.updated=Date.now();save();
  if(c.id!==S.cur||!$('#col'))return null;
  let col=$('#col .col');if(!col){$('#col').innerHTML='<div class="col"></div>';col=$('#col .col')}
  let target=col;
  if(m.group){let g=col.querySelector(`.dgrp[data-g="${m.group}"]`);if(!g){col.insertAdjacentHTML('beforeend',`<div class="dgrp open" data-g="${m.group}"><div class="dbody"></div></div>`);g=col.lastElementChild}target=g.querySelector('.dbody')}
  target.insertAdjacentHTML('beforeend',msgHTML(m));const el=target.lastElementChild;
  const s=$('#scroll');s.scrollTop=s.scrollHeight;return el;
}
function scrollDown(force){const s=$('#scroll');if(!s)return;if(force||s.scrollHeight-s.scrollTop-s.clientHeight<200)s.scrollTop=s.scrollHeight}

/* composer */
const MODES={auto:['Auto','The Moderator decides who answers'],quick:['Quick answer','One agent, the best fit'],all:['Everyone answers','Each agent answers once, in turn'],debate:['Debate','Agents argue, then the Moderator gives a verdict']};
function setMode(){const c=chatData();const m=c.mode||'auto';$('#modeBtn').innerHTML=`${esc(MODES[m][0])} ${ic(I.down)}`;$('#chint').textContent=MODES[m][1]+' · @ to call one agent · Enter to send'}
function wireComposer(){
  const inp=$('#inp');
  const resize=()=>{inp.style.height='auto';inp.style.height=Math.min(inp.scrollHeight,220)+'px'};
  inp.addEventListener('input',()=>{resize();updateSend();mentionCheck()});
  inp.addEventListener('keydown',e=>{
    const mp=$('#mpop');if(mp.classList.contains('show')&&mItems.length){
      if(e.key==='ArrowDown'){e.preventDefault();mSel=(mSel+1)%mItems.length;drawMentions();return}
      if(e.key==='ArrowUp'){e.preventDefault();mSel=(mSel-1+mItems.length)%mItems.length;drawMentions();return}
      if(e.key==='Enter'||e.key==='Tab'){e.preventDefault();applyMention(mSel);return}
      if(e.key==='Escape'){mp.classList.remove('show');mItems=[];return}}
    if(e.key==='Enter'&&!e.shiftKey){e.preventDefault();send()}});
  $('#mpop').addEventListener('mousedown',e=>{const b=e.target.closest('[data-mi]');if(b){e.preventDefault();applyMention(+b.dataset.mi)}});
  $('#sendBtn').onclick=()=>busy?stopRun():send();
  $('#attBtn').onclick=()=>$('#fileIn').click();
  $('#modeBtn').onclick=e=>{const c=chatData();openPop(e.currentTarget,`<div class="ph">How should the room answer?</div>${Object.entries(MODES).map(([k,v])=>`<button class="opt" data-md="${k}"><span><b style="font-weight:500">${v[0]}</b><span class="desc">${v[1]}</span></span>${(c.mode||'auto')===k?`<span class="r">${ic(I.check)}</span>`:''}</button>`).join('')}`,{w:290,up:true}).onclick=ev=>{const o=ev.target.closest('[data-md]');if(!o)return;c.mode=o.dataset.md;save();setMode();closePop();inp.focus()}};
  $('#col').onclick=onTranscriptClick;
  const dock=$('#dock');
  ['dragenter','dragover'].forEach(t=>$('.chatwrap').addEventListener(t,e=>{if(e.dataTransfer&&[...e.dataTransfer.types].includes('Files')){e.preventDefault();dock.classList.add('drop-over')}}));
  ['dragleave','drop'].forEach(t=>$('.chatwrap').addEventListener(t,e=>{if(t==='dragleave'&&e.relatedTarget&&$('.chatwrap').contains(e.relatedTarget))return;dock.classList.remove('drop-over')}));
  $('.chatwrap').addEventListener('drop',e=>{e.preventDefault();addFiles(e.dataTransfer.files)});
  $('#cfiles').onclick=e=>{const r=e.target.closest('[data-rmf]');if(r){attach.splice(+r.dataset.rmf,1);renderAttach();updateSend()}};
  if($('#micBtn'))$('#micBtn').onclick=toggleDictation;
  updateSend();
}
function updateSend(){const b=$('#sendBtn');if(!b)return;const v=$('#inp').value.trim();
  b.innerHTML=busy?ic(I.stop):ic(I.send);b.classList.toggle('ready',busy||!!v||attach.length>0);b.title=busy?'Stop (Esc)':'Send';
  const ms=[...v.matchAll(/@(\w+)/g)].map(x=>Object.values(S.agents).find(a=>a.name.toLowerCase()===x[1].toLowerCase())).filter(Boolean);
  b.style.setProperty('--sendc',!busy&&ms.length===1?agVar(ms[0]):'var(--green)');}
let mItems=[],mSel=0;
function mentionCheck(){const inp=$('#inp');const before=inp.value.slice(0,inp.selectionStart);const m=before.match(/(^|\s)([@/])(\w*)$/);const p=$('#mpop');
  if(!m){p.classList.remove('show');mItems=[];return}const q=m[3].toLowerCase(),c=chatData();
  if(m[2]==='@')mItems=[{k:'all',label:'@all',d:'Everyone in the room'},...c.agents.map(id=>({k:id,label:A(id).name,d:A(id).role,a:A(id)})),...Object.values(S.agents).filter(a=>!c.agents.includes(a.id)).map(a=>({k:a.id,label:a.name,d:'Not in this chat — adds them',a,add:true}))].filter(x=>x.label.toLowerCase().replace('@','').startsWith(q));
  else mItems=[{k:'/debate',label:'/debate',d:'Start a debate with a verdict'},{k:'/summarize',label:'/summarize',d:'The Moderator sums up the chat'},{k:'/vote',label:'/vote',d:'Each agent votes in one line'}].filter(x=>x.k.startsWith('/'+q));
  if(!mItems.length){p.classList.remove('show');return}mSel=Math.min(mSel,mItems.length-1);drawMentions();p.classList.add('show')}
function drawMentions(){$('#mpop').innerHTML=mItems.map((x,i)=>`<button class="opt ${i===mSel?'hl':''}" data-mi="${i}">${x.a?avatar(x.a,'sm'):`<span class="av sm mod" style="--ag:var(--green-text)">${x.k==='all'?'∗':'/'}</span>`}<b style="font-weight:500">${esc(x.label)}</b><span class="d">${esc(x.d)}</span></button>`).join('')}
function applyMention(i){const x=mItems[i];if(!x)return;const inp=$('#inp');const pos=inp.selectionStart,b=inp.value.slice(0,pos),a=inp.value.slice(pos);
  const ins=x.k.startsWith('/')?x.k+' ':(x.k==='all'?'@all ':'@'+A(x.k).name+' ');const nb=b.replace(/([@/])(\w*)$/,ins);inp.value=nb+a;inp.selectionStart=inp.selectionEnd=nb.length;
  if(x.add){const c=chatData();c.agents.push(x.k);save();renderChatHeader();renderSide();toast(A(x.k).name+' joined this chat')}
  mSel=0;mItems=[];$('#mpop').classList.remove('show');inp.focus();updateSend()}

/* attachments */
$('#fileIn').onchange=e=>{addFiles(e.target.files);e.target.value=''};
const TEXTY=/\.(txt|md|csv|json|js|ts|cs|sql|html|css|py|xml|yaml|yml|java|cpp|c|h|log)$/i;
async function readFileObj(f){const size=f.size<1024?f.size+' B':f.size<1048576?Math.round(f.size/1024)+' KB':(f.size/1048576).toFixed(1)+' MB';
  const o={name:f.name,size,kind:'file'};
  if(f.type.startsWith('image/')){o.kind='image';o.blob=f;o.url=URL.createObjectURL(f)}
  else if(TEXTY.test(f.name)||f.type.startsWith('text/')){if(f.size<400000){o.text=(await f.text()).slice(0,12000)}}
  return o}
async function addFiles(list){for(const f of list){attach.push(await readFileObj(f))}renderAttach();updateSend();$('#inp')?.focus()}
function renderAttach(){const c=$('#cfiles');if(c)c.innerHTML=attach.map((f,i)=>fileChip(f,i,true)).join('')}

/* transcript clicks */
function onTranscriptClick(e){
  const c=chatData();
  const pk=e.target.closest('[data-pick]');if(pk){const id=pk.dataset.pick;if(A(id).mod){toast('The Moderator joins every chat');return}c.agents=c.agents.includes(id)?c.agents.filter(x=>x!==id):[...c.agents,id];save();pk.classList.toggle('on');pk.classList.toggle('off');renderChatHeader();return}
  if(e.target.closest('[data-newag]')){go('new-agent');return}
  const sg=e.target.closest('[data-s]');if(sg){c.mode='debate';setMode();$('#inp').value=sg.dataset.s;send();return}
  const tg=e.target.closest('[data-tg]');if(tg){const g=c.groups[tg.dataset.tg];g.open=!g.open;save();tg.parentElement.classList.toggle('open',g.open);return}
  const rp=e.target.closest('[data-reply]');if(rp){const inp=$('#inp');inp.value=`@${A(rp.dataset.reply).name} `+inp.value.replace(/^@\w+\s/,'');inp.focus();updateSend();return}
  const msgEl=e.target.closest('[data-mid]');const m=msgEl?c.messages.find(x=>x.id===msgEl.dataset.mid):null;
  if(e.target.closest('[data-copy]')&&m){navigator.clipboard?.writeText(m.text).then(()=>toast('Copied'),()=>toast('Copy blocked here'));return}
  if(e.target.closest('[data-copyv]')&&m){navigator.clipboard?.writeText(`${m.title}\n${m.summary}\n\n${m.votes.map(v=>`${A(v.agent)?.name}: ${v.stance} — ${v.why}`).join('\n')}\n\nRecommendation: ${m.rec}`).then(()=>toast('Verdict copied'),()=>toast('Copy blocked here'));return}
  if(e.target.closest('[data-remember]')&&m){const f=m.text.split(/(?<=[.!?])\s/)[0];c.memory.push(f);save();toast('Saved to this chat\'s memory');return}
  if(e.target.closest('[data-say]')&&m){speakLines([{text:m.text,voice:A(m.agent)?.voice}]);return}
  if(e.target.closest('[data-sayv]')&&m){speakLines([{text:`Verdict. ${m.title}. ${m.summary}. Recommendation: ${m.rec}`,voice:'buttery'}]);return}
  if(e.target.closest('[data-again]')){if(!busy)runRoom(c,null,{forceMode:'debate',again:true});return}
  const j=e.target.closest('[data-jump]');if(j){const idx=c.messages.indexOf(m);for(let k=idx-1;k>=0;k--){if(c.messages[k].agent===j.dataset.jump&&c.messages[k].type==='agent'){const el=document.querySelector(`[data-mid="${c.messages[k].id}"]`);if(el){el.closest('.dgrp')?.classList.add('open');el.scrollIntoView({block:'center',behavior:'smooth'});el.animate([{background:'var(--hover)'},{background:'transparent'}],{duration:1400})}break}}return}
  const pm=e.target.closest('[data-perm]');if(pm&&m){m.state=pm.dataset.perm;save();msgEl.outerHTML=msgHTML(m);
    if(m.state!=='deny')runFollowup(c,m.agent,`The user ${m.state==='always'?'allowed you to control their desktop for this chat':'allowed you once'} to ${m.action}. In this prototype the desktop action is simulated. Confirm in one or two sentences what you did and offer the obvious next step.`,`Done — ${m.action.replace(/^open/,'opened')}. Nothing else on your desktop was touched. What should I do next?`);
    else runFollowup(c,m.agent,`The user denied permission to ${m.action}. Acknowledge in one sentence and offer an alternative that does not need desktop control.`,`Understood, I won't touch your desktop. I can write out the steps for you to do it yourself instead.`);return}
  const sa=e.target.closest('[data-sysact]');if(sa){const a=sa.dataset.sysact;if(a==='memory')openDrawer('memory');if(a==='retry'){const last=[...c.messages].reverse().find(x=>x.type==='user');if(last&&!busy)runRoom(c,last)}if(a==='demo'){demoMode=true;toast('Demo replies on — scripted, not live')}return}
}

/* send */
function send(){
  if(busy)return;const inp=$('#inp');let v=inp.value.trim();if(!v&&!attach.length)return;
  let c=cur();
  if(!S.cur||!c){const d=draft||newDraft();c={id:'c'+uid(),title:titleOf(v||attach[0]?.name||'New chat'),project:d.project,agents:[...d.agents],mode:d.mode||'auto',rounds:1,chatty:'balanced',starred:false,updated:Date.now(),memory:[],groups:{},messages:[]};
    S.chats.unshift(c);S.cur=c.id;draft=null;if(c.project){const p=projById(c.project);p.updated=Date.now()}save();
    history.replaceState(null,'','#chat-'+c.id);renderSide(true);renderChatHeader();$('#col').innerHTML='<div class="col"></div>'}
  const m={id:uid(),type:'user',text:v||'(attached files)',time:Date.now(),files:attach.map(f=>({name:f.name,size:f.size,kind:f.kind,text:f.text,url:f.url,blob:f.blob}))};
  attach=[];renderAttach();inp.value='';inp.style.height='auto';$('#mpop').classList.remove('show');
  appendMsg(c,m);updateSend();runRoom(c,m);
}
function titleOf(t){t=t.replace(/@\w+/g,'').replace(/^\/\w+/,'').replace(/\s+/g,' ').trim();if(t.length>44)t=t.slice(0,42).replace(/\s\S*$/,'')+'…';return t?t[0].toUpperCase()+t.slice(1):'New chat'}
function stopRun(){if(!busy)return;stopFlag=true;try{abortCtl&&abortCtl.abort()}catch(e){}}

/* =====================================================================
   The room engine
   ===================================================================== */
function setBusy(c,b,agent=null){busy=b;busyAgent=b?agent:null;c._live=b;
  $$('.av[data-av]').forEach(el=>el.classList.toggle('live',!!agent&&el.dataset.av===agent&&!!el.closest('#ctop,.sub-in')));updateSend();
  const row=$(`#sideList .crow[data-c="${c.id}"] > .nrow`);if(row){const l=row.querySelector('.live');if(b&&!l)row.querySelector('.t').insertAdjacentHTML('afterend','<span class="live"></span>');if(!b&&l)l.remove()}}
function transcriptText(c,max=40){
  const ms=c.messages.filter(m=>m.type==='user'||m.type==='agent'||m.type==='verdict'||m.type==='note').slice(-max);
  return ms.map(m=>{if(m.type==='user')return `[${S.user.name||'User'} (the user)]: ${m.text}${m.files&&m.files.length?`\n  (attached: ${m.files.map(f=>f.name).join(', ')})`:''}`;
    if(m.type==='agent')return `[${A(m.agent)?.name||'Agent'}]${m.replyTo?` (replying to ${A(m.replyTo)?.name})`:''}: ${m.text}`;
    if(m.type==='verdict')return `[Moderator — verdict]: ${m.title}. ${m.summary}. Recommendation: ${m.rec}`;
    return `[Moderator]: ${m.text}`}).join('\n\n');
}
const STOP=new Set('the a an and or but if then of to in on at for with from by is are was were be been it this that these those you your we our they their i me my he she his her them as not no do does did can could should would will just about into over under than so what which who how why when where also very more most some any all each one two'.split(' '));
const toks=t=>String(t||'').toLowerCase().replace(/[^a-z0-9\u0600-\u06ff ]/g,' ').split(/\s+/).filter(w=>w.length>2&&!STOP.has(w));
function relevant(list,query,k){const q=new Set(toks(query));if(!q.size)return list.slice(-k);
  return list.map((x,i)=>({x,i,s:toks(x).reduce((n,w)=>n+(q.has(w)?1:0),0)})).filter(o=>o.s>0).sort((a,b)=>b.s-a.s||b.i-a.i).slice(0,k).sort((a,b)=>a.i-b.i).map(o=>o.x)}
function lineOf(m){if(m.type==='user')return `[${S.user.name||'User'} (the user)]: ${m.text}${m.files&&m.files.length?`\n  (attached: ${m.files.map(f=>f.name).join(', ')})`:''}`;
  if(m.type==='agent')return `[${A(m.agent)?.name||'Agent'}]${m.replyTo?` (replying to ${A(m.replyTo)?.name})`:''}: ${m.text}`;
  if(m.type==='verdict')return `[Moderator — verdict]: ${m.title}. ${m.summary}. Recommendation: ${m.rec}`;
  if(m.type==='note')return `[Moderator]: ${m.text}`;return ''}
/* Vector recall: before a live reply, ask the server for the memory closest in MEANING to the question
   (embeddings ranked by SQL Server's VECTOR_DISTANCE). If that fails, memoryBlock uses keyword recall. */
let vecRecall=null;
function recallInputs(c){const conv=c.messages.filter(m=>['user','agent','verdict','note'].includes(m.type));
  const lastUser=[...c.messages].reverse().find(m=>m.type==='user');return {conv,q:lastUser?lastUser.text:''}}
async function prepareRecall(c,a,signal){
  vecRecall=null;
  if(memMode(c)==='total'||typeof window.legatusRecall!=='function')return;
  const {conv,q}=recallInputs(c);const lists={};
  const older=conv.slice(0,-8).slice(-400).map(lineOf);if(older.length)lists.older=older;
  if(S.aboutYou.length>6)lists.about=S.aboutYou.slice(-60);
  if(a.memory.length)lists.mine=a.memory;
  if(!q.trim()||!Object.keys(lists).length)return;
  const r=await window.legatusRecall(q,lists,4,signal);if(!r)return;
  const pick=name=>Array.isArray(r[name])?r[name].map(i=>lists[name][i]).filter(x=>x!==undefined):null;
  vecRecall={key:c.id+'|'+a.id+'|'+q,older:pick('older'),about:pick('about'),mine:pick('mine')};
}
function memoryBlock(c,a){
  const mode=memMode(c);const {conv,q}=recallInputs(c);
  const v=vecRecall&&vecRecall.key===c.id+'|'+a.id+'|'+q?vecRecall:null;
  if(mode==='total'){
    return {mem:`${S.aboutYou.length?`What the council knows about the user (long-term memory):\n- ${S.aboutYou.join('\n- ')}\n`:''}${a.memory.length?`Your own notes from earlier chats:\n- ${a.memory.join('\n- ')}\n`:''}${c.memory.length?`Memory pinned in this chat:\n- ${c.memory.join('\n- ')}\n`:''}`,
      conv:conv.map(lineOf).join('\n\n'),label:'Total recall — full chat and every note'}}
  const recent=conv.slice(-8);const older=conv.slice(0,-8);
  const olderLines=older.map(lineOf);const recalled=v?.older||relevant(olderLines,q,4);
  const about=S.aboutYou.length<=6?S.aboutYou:(v?.about||relevant(S.aboutYou,q,4)).concat(S.aboutYou.slice(0,2)).filter((x,i,arr)=>arr.indexOf(x)===i);
  const mine=v?.mine||relevant(a.memory,q,4);
  return {mem:`${about.length?`What the council knows about the user (most relevant):\n- ${about.join('\n- ')}\n`:''}${mine.length?`Your own relevant notes from earlier chats:\n- ${mine.join('\n- ')}\n`:''}${c.memory.length?`Pinned in this chat (decisions and constraints — always respect these):\n- ${c.memory.join('\n- ')}\n`:''}${c.summary?`Running summary of the earlier conversation:\n${c.summary}\n`:''}${recalled.length?`Earlier messages that relate to the current question:\n${recalled.join('\n')}\n`:''}`,
    conv:(older.length?`(${older.length} earlier messages are summarised above.)\n\n`:'')+recent.map(lineOf).join('\n\n'),label:v?'Smart recall — summary, pinned notes and memory found by meaning':'Smart recall — summary, pinned notes and relevant memory'}
}
function filesBlock(c){const lastUser=[...c.messages].reverse().find(m=>m.type==='user');const fs=[];
  c.messages.filter(m=>m.files&&m.files.length).forEach(m=>m.files.forEach(f=>fs.push({f,recent:m===lastUser})));
  const p=c.project?projById(c.project):null;const kf=p?p.files:[];
  let out='';if(kf.length)out+='\nProject knowledge files:\n'+kf.map(f=>`--- ${f.name} ---\n${(f.text||'(not readable)').slice(0,4000)}`).join('\n');
  if(fs.length)out+='\nFiles the user attached in this chat:\n'+fs.map(({f,recent})=>`--- ${f.name} ---\n${f.text?f.text.slice(0,recent||memMode(c)==='total'?12000:600):f.kind==='image'?'(image — shown to you directly if attached to the latest message)':'(binary file; contents not readable in this prototype)'}`).join('\n');
  return out}
const TEMPER={gentle:'Gentle: warm and encouraging; you still say when something is wrong, kindly.',direct:'Direct: plain and to the point.',brutal:'Brutal: blunt and unsparing about weak ideas — but fair, never insulting.'};
const LENGTH={brief:'Be concise: a short, direct answer. But never cut a deliverable short — if the user asks for a list, plan, code or draft, give all of it.',
  normal:'Give a complete, useful answer — usually one to three short paragraphs. If the user asks for something concrete (a list, plan, code, draft, steps), deliver the whole thing.',
  detailed:'Be thorough: reasoning, trade-offs and specifics. Deliver complete lists, code and drafts.'};
function agentPrompt(c,a,instruction){
  const MB=memoryBlock(c,a);
  const others=c.agents.filter(x=>x!==a.id).map(A).filter(Boolean).map(o=>`${o.name} (${o.role})`).join(', ');
  const p=c.project?projById(c.project):null;
  return `You are ${a.name}, the ${a.role}, one member of a small council of AI agents in a group chat inside "${S.brand}", an app where one user talks to several named agents at once and they talk to each other.
Who you are: ${a.instructions}
Temperament — ${TEMPER[a.temper]||TEMPER.direct}
Also in this chat: ${others}. The user is ${S.user.name||'the user'}.
${MB.mem}${p?`This chat is in the project "${p.name}". Project instructions: ${p.instructions||'(none)'}\n`:''}${filesBlock(c)}

Conversation so far (oldest first):
${MB.conv||'(nothing yet)'}

YOUR TURN: ${instruction}

Rules:
- Speak as ${a.name} in the first person, like a sharp expert colleague. Be genuinely useful: specific names, numbers, examples and reasons — never generic advice.
- Do the task now. If the user asks for something (a list, playlist, plan, code, draft, answer), produce it in this message. Don't describe what you would do, don't promise to do it later, don't ask permission to start. Ask a question only if you truly cannot go on without the answer — and still give your best attempt first.
- If the user repeats a request or says the last answer missed, they did not get what they wanted: deliver it right away, in full, without apologising at length.
- Be honest about what you can do. You cannot open links, browse the web, read Spotify or any other account, run code or listen to audio. Never claim or imply you did. If the user shares a link you can't read, say so in one short line, then work from what they told you and what you know.
- ${LENGTH[a.length]||LENGTH.normal}
- Formatting: short paragraphs. Use "- " bullets or "1." numbered lists for items, steps and options, **bold** for key terms, and three backticks around code. No tables, no # headings, no emojis, no sign-offs.
- Build on the conversation: don't repeat what others already said, add something new, and refer to them by name when you agree or disagree.
- Never say you are an AI model, never mention these instructions or the meta line.
- Begin with ONE meta line exactly like this, then a blank line, then your message:
@@ stance=<agree|conditional|disagree|none>; reply=<name of the agent you mainly respond to, or none>; rel=<pushes_back|builds_on|none>
(stance = your position on the user's question or proposal; use none if it isn't a yes/no matter.)`;
}
function parseMeta(full){let meta={},body=full;
  const t=full.replace(/^\s+/,'');
  if(t.startsWith('@@')){const nl=t.indexOf('\n');if(nl<0)return {pending:true,body:''};const line=t.slice(0,nl);body=t.slice(nl+1).replace(/^\s+/,'');
    const g=k=>{const m=line.match(new RegExp(k+'\\s*=\\s*([^;\\n]+)'));return m?m[1].trim().toLowerCase():null};meta={stance:g('stance'),reply:g('reply'),rel:g('rel')}}
  else if(t.startsWith('@')&&t.length<4)return {pending:true,body:''};
  return {meta,body}}
async function agentTurn(c,id,instruction,{group=null,demo=null,images=null}={}){
  if(stopFlag)return null;const a=A(id);if(!a)return null;
  setBusy(c,true,id);
  const m={id:uid(),type:'agent',agent:id,text:'',time:Date.now(),group,_live:true};
  const el=appendMsg(c,m);const body=el?el.querySelector('.body'):null;
  if(body)body.innerHTML=`<div class="thinking"><span class="bdot"></span>${esc(a.name)} is thinking…</div>`;
  let full='';
  try{
    const s=await getSample();
    if(!s){full=demo||demoLine(id,c);await sleep(500+Math.random()*500);
      if(body){let shown='';const w=full.split(/(\s+)/);for(let k=0;k<w.length&&!stopFlag;k++){shown+=w[k];if(k%3===0){body.innerHTML=md(shown)+'<span class="caret"></span>';scrollDown()}await sleep(16)}}
    } else {
      abortCtl=new AbortController();
      await prepareRecall(c,a,abortCtl.signal);
      if(stopFlag)throw Object.assign(new Error('stopped'),{name:'AbortError'});
      full=await askText(agentPrompt(c,a,instruction),{signal:abortCtl.signal,onText:t=>{const {pending,body:b}=parseMeta(t);if(!body||pending||!b)return;body.innerHTML=md(b)+'<span class="caret"></span>';scrollDown()}});
      m.provider='Claude';
    }
  }catch(e){
    if(stopFlag||e?.name==='AbortError'||e?.code==='aborted'){full=body&&!body.querySelector('.thinking')?body.textContent:''}
    else{ m.type='sys';m.err=true;
      if(e?.code==='not_granted'){m.text='Live agents need your permission to use Claude.';m.action='demo';m.actionLabel='Use demo replies instead';}
      else if(e?.code==='plan_limit'){m.text=e.message||'You have reached your plan limit.';}
      else if(e?.code==='rate_limited'){m.text='Too many requests right now — wait a few seconds.';m.action='retry';m.actionLabel='Retry';}
      else {m.text=`${a.name} couldn't answer${e?.message?': '+e.message:''}.`;m.action='retry';m.actionLabel='Retry';}
      delete m._live;if(el)el.outerHTML=msgHTML(m);save();setBusy(c,false);stopFlag=true;return null}
  }
  const {meta,body:txt}=parseMeta(full||'');
  m.text=(txt||full||'').trim()||'…';delete m._live;
  if(meta){const st=meta.stance;if(['agree','conditional','disagree'].includes(st))m.stance=st;
    const r=meta.reply&&meta.reply!=='none'?Object.values(S.agents).find(x=>x.name.toLowerCase()===meta.reply.replace(/[^a-z ]/g,'').trim()):null;
    if(r&&r.id!==id&&c.agents.includes(r.id)){m.replyTo=r.id;if(meta.rel==='pushes_back'||meta.rel==='builds_on')m.rel=meta.rel}}
  if(stopFlag&&!m.text.trim())m.text='(stopped)';
  save();if(el){const n=document.createElement('div');n.innerHTML=msgHTML(m);el.replaceWith(n.firstElementChild)}
  setBusy(c,true,null);return m;
}
function note(c,text){appendMsg(c,{id:uid(),type:'note',text,time:Date.now()})}
function sys(c,text,extra={}){appendMsg(c,{id:uid(),type:'sys',text,time:Date.now(),...extra})}
function namesList(ids){const n=ids.map(x=>A(x).name);return n.length<2?n.join(''):n.slice(0,-1).join(', ')+' and '+n.at(-1)}
async function moderatorRoute(c,text,members){
  if(!(await getSample()))return heuristicRoute(c,text,members);
  try{const r=await askJSON(`You are the Moderator of a group chat in "${S.brand}". Decide how the council should handle the user's newest message.
Council: ${members.map(id=>`${A(id).name} (${A(id).role}): ${A(id).blurb}`).join('; ')}.
Room setting: ${c.chatty||'balanced'} (quiet = prefer one agent; lively = prefer several).
Recent conversation:
${transcriptText(c,12)}

Return JSON only: {"route":"one"|"all"|"debate","agents":["Name", ...],"note":"one short sentence (max 14 words) announcing who speaks and why, in a calm chair's voice","brief":"1–2 sentences telling the chosen agent(s) exactly what the user needs in this reply, e.g. 'Write the full 15-song playlist, artist – title, grouped by mood.'"}
Guidance:
- "one" when the user wants something made or answered: a list, plan, code, draft, explanation or fact. Pick the single agent best able to deliver it in full.
- "all" when several different perspectives genuinely help (2–4 agents).
- "debate" only for real decisions where the user wants opinions: should we / which is better / is this a good idea (2–4 agents).
- If the user repeats a request or complains that an answer missed, they still don't have what they asked for: route "one" to the best agent and say in the brief exactly what to deliver.
- Agents cannot browse the web or open links. Never promise that anyone will analyse a link; brief them to work from what the user said.`,{tier:'quick',signal:abortCtl?.signal});
    const ids=(r.agents||[]).map(n=>members.find(id=>A(id).name.toLowerCase()===String(n).toLowerCase())).filter(Boolean);
    return {route:['one','all','debate'].includes(r.route)?r.route:'one',agents:ids.length?ids:[members[0]],note:r.note||'',brief:r.brief||''};
  }catch(e){if(e?.code==='not_granted')throw e;return heuristicRoute(c,text,members)}
}
function heuristicRoute(c,text,members){const t=text.toLowerCase();
  if(/\b(should|which|better|vs|versus|worth|good idea|decide)\b/.test(t)&&members.length>1)return {route:'debate',agents:members,note:'A decision — let\'s hear everyone, then I\'ll call it.'};
  const pick=/\b(code|build|bug|sql|api|deploy|c#|server|database|index|schema)\b/.test(t)?'josh':/\b(risk|sure|evidence|proof|wrong)\b/.test(t)?'andrew':/\b(research|source|study|data)\b/.test(t)?'mira':/\b(write|copy|tagline|name|email|headline)\b/.test(t)?'zara':/\b(explain|learn|understand|teach|quiz)\b/.test(t)?'sana':'athena';
  const id=members.includes(pick)?pick:members[0];return {route:'one',agents:[id],note:`${A(id).name} takes this one.`}}
async function runRoom(c,userMsg,opts={}){
  stopFlag=false;setBusy(c,true);abortCtl=new AbortController();
  const members=c.agents.filter(x=>!A(x)?.mod&&A(x));
  const text=userMsg?userMsg.text:'';const low=text.toLowerCase();
  const images=userMsg?.files?.filter(f=>f.blob).map(f=>f.blob);
  try{
    if(!members.length){note(c,'It\'s only me in here. Add an agent from the header to get started.');return}
    const ment=[...low.matchAll(/@(\w+)/g)].map(x=>x[1]);const all=ment.some(x=>x==='all'||x==='everyone')||/\b(all of you|everyone|everybody|you guys)\b/.test(low);
    const direct=[...new Set(ment.map(n=>members.find(id=>A(id).name.toLowerCase()===n)).filter(Boolean))];
    let mode=opts.forceMode||(low.startsWith('/debate')?'debate':low.startsWith('/summarize')?'summarize':low.startsWith('/vote')?'vote':null);
    if(!mode&&/\b(open|launch|start|run)\b.*\b(vs ?code|visual studio|chrome|notepad|terminal|folder|app|ssms|explorer)\b/.test(low)){await permission(c,direct[0]||members.find(x=>A(x).tools.includes('Desktop control'))||members[0],text);return}
    if(!mode){if(direct.length&&!all)mode='direct';else if(all)mode=c.mode==='debate'?'debate':'all';else mode=c.mode||'auto'}
    if(mode==='summarize'){await moderatorSays(c,'Summarise this chat so far for the user in 3–5 sentences: what was asked, where each agent stands, what was decided, what is still open.');return}
    if(mode==='vote'){note(c,`Vote: ${namesList(members)} — one line each.`);for(const id of members){if(stopFlag)break;await agentTurn(c,id,'VOTE. Give your yes/no position on the user\'s latest question in ONE sentence with your single best reason.')}return}
    if(mode==='direct'){for(const id of direct){if(stopFlag)break;await agentTurn(c,id,'The user addressed you directly. Answer them. If another agent in the chat has a relevant earlier point, you may reference it by name.',{images})}}
    else if(mode==='all'){note(c,`Everyone answers — ${namesList(members)}.`);for(const id of members){if(stopFlag)break;await agentTurn(c,id,'Everyone is answering in turn. Give your own angle with real substance. If someone already answered, don\'t repeat them — add to it or push back by name.',{images})}}
    else if(mode==='debate'){await debate(c,members,text,opts.again)}
    else { // auto & quick
      const r=await moderatorRoute(c,text,members);if(stopFlag)return;
      if(mode==='quick'){r.route='one';r.agents=[r.agents[0]]}
      if(r.route==='debate')await debate(c,r.agents.length>1?r.agents:members,text);
      else{if(r.note)note(c,r.note);for(const id of r.agents.slice(0,r.route==='one'?1:4)){if(stopFlag)break;await agentTurn(c,id,(r.route==='one'?'The Moderator picked you to answer the user\'s latest message. Give them the complete answer they need right now.':'Several agents are answering in turn. Give your own angle with real substance; don\'t repeat others; push back by name where you disagree.')+(r.brief?`\nThe Moderator\'s brief: ${r.brief}`:''),{images})}}
    }
  }catch(e){if(e?.code==='not_granted'){sys(c,'Live agents need your permission to use Claude.',{err:true,action:'demo',actionLabel:'Use demo replies instead'})}else if(!(stopFlag||e?.name==='AbortError')){sys(c,'Something went wrong. '+(e?.message||''),{err:true,action:'retry',actionLabel:'Retry'})}}
  finally{
    if(stopFlag&&c.id===S.cur)sys(c,'You stopped the room.');
    setBusy(c,false);busyAgent=null;stopFlag=false;$$('.av.live').forEach(x=>x.classList.remove('live'));
    if(userMsg){extractMemory(c);updateSummary(c)}
  }
}
async function debate(c,members,text,again){
  const gid='g'+uid();c.groups[gid]={open:true};const rounds=c.rounds||1;
  note(c,again?`Another round — ${namesList(members)}, sharper this time.`:`Debate · ${namesList(members)} · ${rounds===1?'one round':rounds+' rounds'} of rebuttals, then a verdict.`);
  for(const id of members){if(stopFlag)return;await agentTurn(c,id,again?'ANOTHER ROUND. The user wants the debate to continue past the last verdict. Give a sharper, updated position in 3–5 sentences — change your mind if the arguments warrant it.':'OPENING STATEMENT. Take a clear side on the user\'s question and argue it in one solid paragraph (3–6 sentences) with your strongest, most specific reasons. It is fine to disagree with anyone who already spoke.',{group:gid})}
  for(let r=0;r<rounds;r++){const order=r%2?[...members].reverse():[...members.slice(-1),...members.slice(0,-1)];
    for(const id of order){if(stopFlag)return;await agentTurn(c,id,'REBUTTAL. Respond directly to ONE specific point another agent made in this debate — name them. Push back if you disagree, build on it if you agree. 2–4 sentences with a concrete reason. Do not restate your opening.',{group:gid})}}
  if(stopFlag)return;
  setBusy(c,true,'moderator');
  const turns=c.messages.filter(m=>m.group===gid&&m.type==='agent');
  let v;
  try{
    if(await getSample()){const r=await askJSON(`You are the Moderator of a debate between AI agents in "${S.brand}". Give the user a fair verdict.
User's question: ${text||'(continued debate)'}
Debate:
${turns.map(m=>`[${A(m.agent).name}]: ${m.text}`).join('\n\n')}

Return JSON only: {"title":"the decision in at most 9 words, phrased as a recommendation","votes":[{"agent":"Name","stance":"agree|conditional|disagree","why":"max 14 words: their core reason"}],"recommendation":"2–3 sentences: the concrete next step and why","summary":"one short line like '2 agree · Andrew agrees with conditions'"}
"stance" = how each agent relates to the title's decision. Include every agent who spoke: ${namesList(members)}.`,{tier:'default',signal:abortCtl?.signal});
      v={title:r.title,summary:r.summary,rec:r.recommendation,votes:(r.votes||[]).map(x=>({agent:members.find(id=>A(id).name.toLowerCase()===String(x.agent).toLowerCase()),stance:['agree','conditional','disagree'].includes(x.stance)?x.stance:'conditional',why:x.why})).filter(x=>x.agent)};
    }
  }catch(e){if(stopFlag)return}
  if(!v){v={title:'Go ahead, behind one small test',summary:'',rec:'Do the narrowest version first and run the cheapest test that could prove it wrong. Reopen the debate with the result.',votes:members.map(id=>{const last=[...turns].reverse().find(m=>m.agent===id);return {agent:id,stance:last?.stance||(id==='andrew'?'conditional':'agree'),why:(()=>{const s=(last?.text||'').split(/(?<=[.!?])\s/)[0];return s.length>90?s.slice(0,88).replace(/\s\S*$/,'')+'…':s})()}})};
    const ag=v.votes.filter(x=>x.stance==='agree').length;v.summary=`${ag} of ${v.votes.length} agree`}
  c.groups[gid]={open:false,settled:true};
  c.messages.push({id:uid(),type:'verdict',time:Date.now(),...v,_fresh:true});c.updated=Date.now();save();
  if(c.id===S.cur){renderTranscript();const vEl=$('.verdict:last-of-type');scrollDown(true)}
  delete c.messages.at(-1)._fresh;
}
async function moderatorSays(c,instruction){
  const mod=A('moderator');const m=await agentTurn(c,'moderator',instruction);return m}
async function runFollowup(c,id,instruction,demoText){if(busy)return;stopFlag=false;setBusy(c,true);abortCtl=new AbortController();try{await agentTurn(c,id,instruction,{demo:demoText})}finally{setBusy(c,false);busyAgent=null}}
async function permission(c,id,text){
  const a=A(id);const app=(text.match(/\b(vs ?code|visual studio|chrome|notepad|terminal|ssms|explorer|folder)\b/i)||['the app'])[0];
  setBusy(c,true,id);await sleep(600);
  appendMsg(c,{id:uid(),type:'perm',agent:id,time:Date.now(),action:`open ${app.replace(/vs ?code/i,'VS Code')} on your computer`,why:`To do this, ${a.name} needs to control your desktop through the ${S.brand} desktop client. Only this one action — nothing else.`,cmd:`desktop.open("${app.toLowerCase().replace(/\s/g,'')}")`});
}
async function extractMemory(c){
  if(!(await getSample()))return;
  try{const lastUserIdx=c.messages.map(m=>m.type).lastIndexOf('user');const slice=c.messages.slice(Math.max(0,lastUserIdx));
    const ex=slice.map(m=>m.type==='user'?`[User]: ${m.text}`:m.type==='agent'?`[${A(m.agent)?.name}]: ${m.text}`:m.type==='verdict'?`[Verdict]: ${m.title} — ${m.rec}`:'').filter(Boolean).join('\n');
    const r=await askJSON(`You keep the memory for a group chat in "${S.brand}". From the latest exchange, extract only NEW, durable facts worth remembering later: what the user said about themselves or their work, decisions made, constraints, preferences. Also note each agent's position if a debate happened. Skip chit-chat and anything already remembered. Often the right answer is empty lists.
Already remembered about the user: ${S.aboutYou.join(' | ')||'(nothing)'}
Already remembered in this chat: ${c.memory.join(' | ')||'(nothing)'}
Latest exchange:
${ex}
Return JSON only: {"about_user":["max 2 short facts"],"chat":["max 2 short facts"],"positions":{"AgentName":"one short line: the position they took"}}`,{tier:'quick'});
    let n=0;const add=(arr,list)=>{(list||[]).slice(0,2).forEach(f=>{f=String(f).trim();if(f&&!arr.some(x=>x.toLowerCase()===f.toLowerCase())){arr.push(f);n++}})};
    add(S.aboutYou,r.about_user);add(c.memory,r.chat);
    Object.entries(r.positions||{}).forEach(([nm,pos])=>{const a=Object.values(S.agents).find(x=>x.name.toLowerCase()===nm.toLowerCase());if(a&&pos){a.memory.push(`In “${c.title}”: ${pos}`);a.memory=a.memory.slice(-30)}});
    save();if(n&&c.id===S.cur)sys(c,`Memory updated · ${n} new note${n>1?'s':''}`,{action:'memory',actionLabel:'View'});
  }catch(e){}
}
async function updateSummary(c){
  if(memMode(c)!=='smart'||!(await getSample()))return;
  const conv=c.messages.filter(m=>['user','agent','verdict'].includes(m.type));const older=conv.slice(0,-8);
  if(older.length<6||(c.summarisedUpTo||0)>=older.length-4)return;
  try{const r=await askText(`Update the running summary of a group chat in "${S.brand}". Keep every decision, number, name, deadline, open question and step the user agreed to — losing a single step can break their project. Write 4–8 compact sentences, no preamble.
Previous summary: ${c.summary||'(none)'}
Messages to fold in:
${older.slice(c.summarisedUpTo||0).map(lineOf).join('\n')}`,{tier:'quick'});
    c.summary=r.trim();c.summarisedUpTo=older.length;save()}catch(e){}
}
function demoLine(id,c){const last=[...c.messages].reverse().find(m=>m.type==='user');const t=last?last.text.replace(/@\w+/g,'').trim().slice(0,70):'this';
  const L={athena:`Let me frame it first. On “${t}”, the real question is what we prove first, and to whom. Pick one narrow audience, win them clearly, then widen.`,
    josh:`From the build side, “${t}” is doable if we reuse what we have. I'd prototype the risky part first so the ugly bugs show up early.`,
    andrew:`I'll be the annoying one. What evidence do we actually have on “${t}”? Before we commit, I want one cheap test that could prove us wrong.`,
    mira:`Here's what's known on “${t}”, and what isn't. The evidence leans one way, but the sample is small — I'd check it before betting on it.`,
    zara:`In one line: “${t}” only works if the person on the other end gets it in five seconds. Let me draft that line.`,
    sana:`Let's build the intuition for “${t}” first, then the mechanics. Here's the one idea everything else hangs on.`,
    moderator:`So far: the council leans yes, with one condition — a cheap test before committing.`};
  return L[id]||`${A(id).name} here. On “${t}”: start small, check it with real users, keep what works.`}

/* voices */
function speakLines(lines){if(!TTS)return;TTS.speak(lines.map(l=>({text:l.text.slice(0,1900),voice:VOICES.includes(l.voice)?l.voice:'buttery'}))).catch(()=>{})}
function listenRoom(){const c=cur();if(!c)return;const li=c.messages.map(m=>m.type).lastIndexOf('user');const ms=c.messages.slice(li+1);
  const lines=ms.map(m=>m.type==='agent'?{text:`${A(m.agent)?.name}. ${m.text}`,voice:A(m.agent)?.voice}:m.type==='verdict'?{text:`Verdict. ${m.title}. ${m.rec}`,voice:'buttery'}:null).filter(Boolean);
  if(!lines.length){toast('Nothing to read yet');return}speakLines(lines)}
/* dictation */
let dictBase='',dictOn=false;
function setupDictation(){DICT.onPartial(({text})=>{const i=$('#inp');if(i){i.value=dictBase+text;updateSend()}});DICT.onFinal(({text})=>{dictBase+=text+' ';const i=$('#inp');if(i){i.value=dictBase;updateSend()}});
  DICT.onState(({state})=>{dictOn=state==='listening';const b=$('#micBtn');if(b)b.classList.toggle('listening',dictOn)})}
function updateMic(){const b=$('#micBtn');if(b)b.classList.toggle('hidden',!DICT)}
function toggleDictation(){if(!DICT)return;if(dictOn){DICT.stop().catch(()=>{});return}dictBase=$('#inp').value?$('#inp').value+' ':'';DICT.start().catch(e=>{if(e?.code==='not_granted'){DICT=null;updateMic()}})}

/* =====================================================================
   Agent picker (header + sidebar)
   ===================================================================== */
function agentPicker(anchor){
  const c=chatData();const draw=()=>`<div class="ph">In this chat</div>${c.agents.map(id=>{const a=A(id);return `<button class="opt" data-t="${id}">${avatar(a,'sm')}<span><b style="font-weight:500">${esc(a.name)}</b> <span class="d">${esc(a.role)}</span></span><span class="r">${a.mod?ic(I.lock,'style="width:13px;height:13px"'):'Remove'}</span></button>`}).join('')}
    ${Object.values(S.agents).some(a=>!c.agents.includes(a.id))?`<div class="sep"></div><div class="ph">Add from your library</div>${Object.values(S.agents).filter(a=>!c.agents.includes(a.id)).map(a=>`<button class="opt" data-t="${a.id}">${avatar(a,'sm')}<span><b style="font-weight:500">${esc(a.name)}</b> <span class="d">${esc(a.role)}</span></span><span class="r">${ic(I.plus,'style="width:14px;height:14px"')}</span></button>`).join('')}`:''}
    <div class="sep"></div><button class="opt" data-new>${ic(I.plus)}Create a new agent</button>`;
  const p=openPop(anchor,draw(),{w:290,alignRight:anchor.id==='rosterBtn'});
  p.onclick=e=>{const t=e.target.closest('[data-t]');if(t){const id=t.dataset.t;if(A(id).mod){toast('The Moderator stays in every chat');return}
      const inC=c.agents.includes(id);if(!inC&&!canAddCouncilAgent(c.agents))return;
      c.agents=inC?c.agents.filter(x=>x!==id):[...c.agents,id];save();
      if(S.cur&&c.messages.length)sys(c,`${A(id).name} ${inC?'left':'joined'} the chat`);
      p.innerHTML=draw();renderChatHeader();renderSide();if(!S.cur||!c.messages.length)renderTranscript();return}
    if(e.target.closest('[data-new]')){closePop();editorReturn=S.cur?'chat-'+S.cur:'new';go('new-agent')}};
}

/* =====================================================================
   Drawers: memory, chat settings
   ===================================================================== */
function tokEst(c){const a=A(c.agents.find(x=>!A(x)?.mod)||'moderator');try{return Math.round(agentPrompt(c,a,'').length/4)}catch(e){return 0}}
function openDrawer(kind){
  const d=$('#drawer');if(!d)return;const c=cur();if(!c)return;
  if(kind==='memory'){
    const sec=(title,arr,key,hint)=>`<div class="dsec">${title}</div>${hint?`<div class="hint" style="margin:-4px 0 8px">${hint}</div>`:''}${arr.map((t,i)=>`<div class="mem"><span>${esc(t)}</span><button class="x" data-del="${key}:${i}" aria-label="Delete">${ic(I.x,'style="width:13px;height:13px"')}</button></div>`).join('')||'<div class="hint" style="padding:6px 0">Nothing yet.</div>'}`;
    const draw=()=>{d.innerHTML=`<div class="dh"><h2>Memory</h2><button class="ibtn" data-close>${ic(I.x)}</button></div><div class="db">
      <p class="hint" style="margin:0 0 12px;font-size:13px">Every agent reads this before it speaks. After each exchange the Moderator notes anything worth keeping. Delete anything that's wrong.</p>
      <div class="dsec">How much each agent reads</div>${['smart','total'].map(k=>`<button class="mode-card ${memMode(c)===k?'on':''}" data-mm="${k}"><b>${MEMMODES[k][0]}${(c.memoryMode||'')===k?'':memMode(c)===k?'<span class="tag">default</span>':''}</b><span>${MEMMODES[k][1]}</span></button>`).join('')}
      <div class="hint" style="margin:2px 0 4px">About ${tokEst(c).toLocaleString()} tokens per agent turn right now.</div>
      ${memMode(c)==='smart'&&c.summary?`<div class="dsec">Running summary</div><div class="summary-box">${esc(c.summary)}</div>`:''}
      ${sec('This chat',c.memory,'chat')}<div class="addmem"><input class="input" id="addChatMem" placeholder="Add a note for this chat…"><button class="btn" data-add="chat">Add</button></div>
      ${sec('About you — shared by all agents, in every chat',S.aboutYou,'you')}<div class="addmem"><input class="input" id="addYouMem" placeholder="Something every agent should know…"><button class="btn" data-add="you">Add</button></div>
      ${c.agents.filter(id=>!A(id).mod).map(id=>sec(`What ${esc(A(id).name)} remembers`,A(id).memory,'a-'+id)).join('')}</div>`};
    draw();d.onclick=e=>{if(e.target.closest('[data-close]'))return d.classList.remove('show');
      const mm=e.target.closest('[data-mm]');if(mm){c.memoryMode=mm.dataset.mm;save();draw();toast(MEMMODES[mm.dataset.mm][0]+' on for this chat');return}
      const x=e.target.closest('[data-del]');if(x){const [k,i]=x.dataset.del.split(':');(k==='chat'?c.memory:k==='you'?S.aboutYou:A(k.slice(2)).memory).splice(+i,1);save();draw();return}
      const ad=e.target.closest('[data-add]');if(ad){const inp=$(ad.dataset.add==='chat'?'#addChatMem':'#addYouMem');const v=inp.value.trim();if(!v)return;(ad.dataset.add==='chat'?c.memory:S.aboutYou).push(v);save();draw()}};
    d.onkeydown=e=>{if(e.key==='Enter'&&e.target.matches('#addChatMem,#addYouMem'))e.target.nextElementSibling.click()};
  }
  if(kind==='settings'){
    const seg=(k,opts)=>`<div class="seg" data-seg="${k}">${opts.map(o=>`<button data-v="${o[0]}" class="${String(k==='memoryMode'?memMode(c):(c[k]??''))===String(o[0])?'on':''}">${o[1]}</button>`).join('')}</div>`;
    const maxRounds=Math.min(5,Math.max(planRules().maxDebateRounds,Number(c.rounds)||1));
    d.innerHTML=`<div class="dh"><h2>Chat settings</h2><button class="ibtn" data-close>${ic(I.x)}</button></div><div class="db">
      <div class="field"><div class="label">Name</div><input class="input" id="sName" value="${esc(c.title)}"></div>
      <div class="field"><div class="label">How the room answers by default</div>${seg('mode',[['auto','Auto'],['quick','Quick'],['all','Everyone'],['debate','Debate']])}<div class="hint" id="modeHint">${MODES[c.mode||'auto'][1]}.</div></div>
      <div class="field"><div class="label">Rounds of rebuttal in a debate</div>${seg('rounds',Array.from({length:maxRounds},(_,i)=>[i+1,['One','Two','Three','Four','Five'][i]]))}<div class="hint">${planRules().name} allows up to ${planRules().maxDebateRounds} rounds.</div></div>
      <div class="field"><div class="label">How much the Moderator brings in</div>${seg('chatty',[['quiet','Quiet'],['balanced','Balanced'],['lively','Lively']])}<div class="hint">Quiet: one agent answers unless you ask for more. Lively: more voices join in.</div></div>
      <div class="field"><div class="label">Memory</div>${seg('memoryMode',[['smart','Smart recall'],['total','Total recall']])}<div class="hint" id="mmHint">${esc(MEMMODES[memMode(c)][1])}</div></div>
      <div class="dsec">AI providers</div><div class="chain">Claude Haiku 5.5 → Gemini → Groq, switching automatically on errors or limits. <span style="color:var(--ink-3)">In this prototype every reply comes from Claude.</span></div>
      <div class="dsec">Desktop control</div><div class="setrow" style="border-top:0;padding-top:0"><div>Ask before every action<div class="d">Always on. Each action is logged.</div></div><span class="toggle on" style="opacity:.6"></span></div>
      <div class="dsec">Danger zone</div><button class="btn danger" id="sDel">${ic(I.trash)}Delete this chat</button></div>`;
    $('#sName').oninput=e=>{c.title=e.target.value||'Untitled';save();renderChatHeader();renderSide()};
    d.onclick=e=>{if(e.target.closest('[data-close]'))return d.classList.remove('show');
      const b=e.target.closest('[data-seg] button');if(b){const k=b.parentElement.dataset.seg;c[k]=k==='rounds'?+b.dataset.v:b.dataset.v;save();[...b.parentElement.children].forEach(x=>x.classList.toggle('on',x===b));if(k==='mode'){setMode();$('#modeHint').textContent=MODES[c.mode][1]+'.'}if(k==='memoryMode')$('#mmHint').textContent=MEMMODES[c.memoryMode][1];return}
      if(e.target.closest('#sDel')){d.classList.remove('show');chatMenuDelete(c)}};
  }
  d.classList.add('show');
}

/* =====================================================================
   Projects
   ===================================================================== */
function pageTop(title){return `<div class="ptop"><button class="ibtn mob" onclick="document.getElementById('app').classList.add('navopen')">${ic(I.menu)}</button>${$('#app').classList.contains('collapsed')?`<button class="ibtn" onclick="document.getElementById('app').classList.remove('collapsed');route()">${ic('<rect x="3" y="4" width="18" height="16" rx="3"/><path d="M9 4v16"/>')}</button>`:''}<div class="crumb">${title||''}</div></div>`}
function renderProjects(q=''){
  renderSide();const m=$('#main');
  const list=S.projects.filter(p=>(p.name+' '+p.desc).toLowerCase().includes(q.toLowerCase())).sort((a,b)=>b.updated-a.updated);
  m.innerHTML=pageTop()+`<div class="page"><div class="pg"><div class="pg-h"><div><h1>Projects</h1><p>Group chats around a goal, with shared instructions, files and a default council.</p></div><button class="btn pri" id="newProj">${ic(I.plus)}New project</button></div>
    <div class="search">${ic(I.search)}<input class="input" id="pq" placeholder="Search projects" value="${esc(q)}"></div>
    <div class="pgrid">${list.map(p=>{const n=S.chats.filter(c=>c.project===p.id).length;return `<button class="pcard" data-p="${p.id}"><div class="pt">${esc(p.name)}</div><div class="pd">${esc(p.desc||'No description')}</div><div class="pm"><span>${n} chat${n===1?'':'s'} · updated ${ago(p.updated)}</span>${stack(p.roster,4,'xs')}</div></button>`}).join('')}
    ${q?'':`<button class="pcard new" id="newProj2">${ic(I.plus)}<span style="margin-top:6px">New project</span></button>`}</div></div></div>`;
  const pq=$('#pq');pq.oninput=()=>{const v=pq.value;renderProjects(v);const n=$('#pq');n.focus();n.setSelectionRange(v.length,v.length)};
  m.onclick=e=>{const p=e.target.closest('[data-p]');if(p)go('project-'+p.dataset.p);if(e.target.closest('#newProj,#newProj2'))newProjectModal()};
}
function newProjectModal(){
  modal(`<div class="mh"><h2>New project</h2><p>A home for related chats, with instructions every agent follows.</p></div><div class="mb">
    <div class="field"><div class="label">Name</div><input class="input" id="npName" placeholder="e.g. Client: Riverside Café"></div>
    <div class="field"><div class="label">What is it about? <span style="font-weight:400;color:var(--ink-3)">Optional</span></div><textarea class="input" id="npDesc" style="min-height:76px" placeholder="One or two sentences"></textarea></div></div>
    <div class="mf"><button class="btn" data-x>Cancel</button><button class="btn pri" id="npGo">Create project</button></div>`);
  setTimeout(()=>$('#npName').focus(),30);
  $('#modal').onclick=e=>{if(e.target.closest('[data-x]'))closeModal();if(e.target.closest('#npGo')){const n=$('#npName').value.trim();if(!n){$('#npName').focus();return}
    const p={id:'p'+uid(),name:n,desc:$('#npDesc').value.trim(),instructions:'',roster:[...S.defaultRoster],files:[],updated:Date.now()};S.projects.unshift(p);save();closeModal();go('project-'+p.id)}};
}
function renderProject(id){
  const p=projById(id);if(!p)return go('projects');renderSide();const m=$('#main');
  const chats=S.chats.filter(c=>c.project===id).sort((a,b)=>b.updated-a.updated);
  m.innerHTML=pageTop(`<a class="p" href="#projects">Projects</a><span style="color:var(--ink-4)">/</span><span class="t" style="cursor:default">${esc(p.name)}</span>`)+`<div class="page"><div class="proj"><div>
      <h1>${esc(p.name)}</h1><div class="pdesc">${esc(p.desc||'')}</div>
      <div class="composer"><textarea class="inp" id="pInp" rows="2" placeholder="Start a chat in ${esc(p.name)}…"></textarea><div class="cbar"><span style="font-size:12.5px;color:var(--ink-3);padding-left:8px;display:flex;align-items:center;gap:8px">${stack(p.roster,5,'xs')} join by default</span><button class="send ready" id="pSend" aria-label="Start chat">${ic(I.send)}</button></div></div>
      <div class="clist">${chats.map(c=>`<button class="ci" data-c="${c.id}"><div style="min-width:0"><div class="ct">${esc(c.title)}</div><div class="cm">Last message ${ago(c.updated)}</div></div>${stack(c.agents,4,'xs')}</button>`).join('')||'<div class="hint" style="padding:16px 4px;border-top:1px solid var(--line)">No chats yet. Start one above.</div>'}</div></div>
    <div class="rail">
      <div class="rcard"><h4>Instructions <button id="editIns">Edit</button></h4><div class="tx" id="insTx">${esc(p.instructions||'None yet. Tell every agent in this project how to behave.')}</div></div>
      <div class="rcard"><h4>Default council <button id="editRoster">Edit</button></h4><div style="display:flex;flex-direction:column;gap:8px">${p.roster.map(x=>A(x)?`<div style="display:flex;align-items:center;gap:8px;font-size:13px">${avatar(A(x),'xs')}${esc(A(x).name)} <span style="color:var(--ink-3)">${esc(A(x).role)}</span></div>`:'').join('')}</div></div>
      <div class="rcard"><h4>Memory</h4><div class="seg" id="pMem" style="width:100%"><button data-v="smart" class="${(p.memoryMode||S.memoryMode)==='smart'?'on':''}" style="flex:1">Smart recall</button><button data-v="total" class="${(p.memoryMode||S.memoryMode)==='total'?'on':''}" style="flex:1">Total recall</button></div><div class="hint" style="margin-top:8px">${esc(MEMMODES[p.memoryMode||S.memoryMode][1])}</div></div>
      <div class="rcard"><h4>Knowledge <button id="addKf">Add file</button></h4><div class="hint" style="margin:0 0 6px">Text files here are read by every agent in this project.</div>${p.files.map((f,i)=>`<div class="kf">${ic(I.folder,'style="width:14px;height:14px;color:var(--ink-3)"')}<span style="flex:1;min-width:0;overflow:hidden;text-overflow:ellipsis">${esc(f.name)}</span><button class="ibtn" data-rmk="${i}" style="width:24px;height:24px">${ic(I.x,'style="width:12px;height:12px"')}</button></div>`).join('')}</div>
      <button class="btn ghost danger" id="delProj" style="align-self:flex-start">${ic(I.trash)}Delete project</button></div></div></div>`;
  const start=()=>{const v=$('#pInp').value.trim();if(!v)return $('#pInp').focus();draft=newDraft(id);S.cur=null;go('new');setTimeout(()=>{$('#inp').value=v;send()},60)};
  $('#pSend').onclick=start;$('#pInp').onkeydown=e=>{if(e.key==='Enter'&&!e.shiftKey){e.preventDefault();start()}};
  m.onclick=e=>{const c=e.target.closest('[data-c]');if(c)go('chat-'+c.dataset.c);
    if(e.target.closest('#editIns')){const tx=$('#insTx');tx.outerHTML=`<textarea id="insEd">${esc(p.instructions)}</textarea><div style="display:flex;gap:6px;margin-top:8px"><button class="btn pri" id="insSave" style="height:30px">Save</button></div>`;$('#insEd').focus()}
    if(e.target.closest('#insSave')){p.instructions=$('#insEd').value.trim();p.updated=Date.now();save();renderProject(id);toast('Instructions saved')}
    const pm2=e.target.closest('#pMem button');if(pm2){p.memoryMode=pm2.dataset.v;save();renderProject(id);toast(MEMMODES[p.memoryMode][0]+' for every chat in this project');return}
    if(e.target.closest('#editRoster'))rosterModal(p.roster,r=>{p.roster=r;save();renderProject(id)});
    if(e.target.closest('#addKf')){$('#kfIn').onchange=async ev=>{for(const f of ev.target.files){const o=await readFileObj(f);p.files.push({name:o.name,size:o.size,text:o.text});}ev.target.value='';save();renderProject(id)};$('#kfIn').click()}
    const rk=e.target.closest('[data-rmk]');if(rk){p.files.splice(+rk.dataset.rmk,1);save();renderProject(id)}
    if(e.target.closest('#delProj')){modal(`<div class="mh"><h2>Delete “${esc(p.name)}”?</h2><p>Its chats stay in Recents, without the project.</p></div><div class="mf"><button class="btn" data-x>Cancel</button><button class="btn pri" style="background:var(--oxblood);border-color:var(--oxblood)" data-del>Delete project</button></div>`).onclick=ev=>{if(ev.target.closest('[data-x]'))closeModal();if(ev.target.closest('[data-del]')){S.chats.forEach(c=>{if(c.project===id)c.project=null});S.projects=S.projects.filter(x=>x.id!==id);save();closeModal();go('projects')}}}
  };
}
function rosterModal(sel,done){let pick=[...sel];
  const draw=()=>`<div class="mh"><h2>Choose agents</h2><p>The Moderator always joins. ${planRules().name} includes up to ${planRules().maxCouncilAgents===Infinity?'unlimited':planRules().maxCouncilAgents} agents.</p></div><div class="mb">${Object.values(S.agents).map(a=>{const on=a.mod||pick.includes(a.id);return `<button class="pick ${on?'on':''}" style="--ag:${agVar(a)}" data-a="${a.id}">${avatar(a,'sm')}<span><div class="nm">${esc(a.name)}</div><div class="rl">${esc(a.role)}</div></span><span class="check ${on?'on':''}">${a.mod?ic(I.lock,'style="width:10px;height:10px"'):on?ic(I.check):''}</span></button>`}).join('')}</div><div class="mf"><button class="btn" data-x>Cancel</button><button class="btn pri" data-ok>Save</button></div>`;
  const m=modal(draw());m.onclick=e=>{const b=e.target.closest('[data-a]');if(b&&!A(b.dataset.a).mod){const id=b.dataset.a;if(!pick.includes(id)&&!canAddCouncilAgent(pick))return;pick=pick.includes(id)?pick.filter(x=>x!==id):[...pick,id];m.innerHTML=draw();return}
    if(e.target.closest('[data-x]'))closeModal();if(e.target.closest('[data-ok]')){if(!pick.includes('moderator'))pick.unshift('moderator');closeModal();done(pick)}}}

/* =====================================================================
   Agents pages
   ===================================================================== */
let editorReturn=null;
function renderAgents(){
  renderSide();const m=$('#main');const list=Object.values(S.agents);
  m.innerHTML=pageTop()+`<div class="page"><div class="pg"><div class="pg-h"><div><h1>Agents</h1><p>Your council. Call any of them by name with @ in a chat.</p></div><button class="btn pri" id="newAg">${ic(I.plus)}New agent</button></div>
    <div class="agrid">${list.map(a=>{const n=S.chats.filter(c=>c.agents.includes(a.id)).length;return `<button class="agc" style="--ag:${agVar(a)}" data-a="${a.id}">${avatar(a,'md')}<div class="nm">${esc(a.name)}</div><div class="rl">${esc(a.role)}${a.mod?' · in every chat':''}</div><div class="bl">${esc(a.blurb)}</div><div class="meta">In ${n} chat${n===1?'':'s'} · remembers ${a.memory.length} thing${a.memory.length===1?'':'s'}</div></button>`}).join('')}<button class="agc new" id="newAg2">${ic(I.plus)}<span style="margin-top:6px">New agent</span></button></div></div></div>`;
  m.onclick=e=>{const a=e.target.closest('[data-a]');if(a)go('agent-'+a.dataset.a);if(e.target.closest('#newAg,#newAg2')){editorReturn=null;go('new-agent')}};
}
function renderAgentProfile(id){
  const a=A(id);if(!a)return go('agents');renderSide();const m=$('#main');const chats=S.chats.filter(c=>c.agents.includes(id));
  m.innerHTML=pageTop(`<a class="p" href="#agents">Agents</a><span style="color:var(--ink-4)">/</span><span class="t" style="cursor:default">${esc(a.name)}</span>`)+`<div class="page"><div class="prof" style="--ag:${agVar(a)}">
    <div class="ph">${avatar(a,'xl')}<div><h1>${esc(a.name)}</h1><div class="rl">${esc(a.role)}${a.mod?' · joins every chat':''}</div></div></div>
    <div class="ins">“${esc(a.instructions)}”</div>
    <div class="pa">${a.mod?'':`<button class="btn pri" id="talk">${ic(I.plus)}New chat with ${esc(a.name)}</button>`}<button class="btn" id="edit">${ic(I.edit)}Edit</button>${a.mod||['athena','josh','andrew'].includes(id)?'':`<button class="btn ghost danger" id="del">${ic(I.trash)}Delete</button>`}</div>
    <div class="dsec" style="margin-top:30px">Temperament</div><div class="hint" style="font-size:13.5px;color:var(--ink-2)">${esc((TEMPER[a.temper]||'').split(':')[0])} · ${esc(a.creativity)} · ${esc(a.length)} replies · voice “${esc(a.voice)}” · ${esc(a.model)}</div>
    <div class="dsec">Tools</div><div class="hint" style="font-size:13.5px;color:var(--ink-2)">${esc(a.tools.join(' · ')||'None')}</div>
    <div class="dsec">What ${esc(a.name)} remembers</div>${a.memory.map((t,i)=>`<div class="mem"><span>${esc(t)}</span><button class="x" data-dm="${i}" aria-label="Forget">${ic(I.x,'style="width:13px;height:13px"')}</button></div>`).join('')||'<div class="hint">Nothing yet. After debates, the Moderator notes the positions each agent took, so they stay consistent across chats.</div>'}
    <div class="dsec">Chats</div>${chats.map(c=>`<button class="ci" style="display:flex;width:100%;text-align:left;padding:10px 0;border-top:1px solid var(--line);font-size:14px" data-c="${c.id}">${esc(c.title)}<span style="margin-left:auto;color:var(--ink-3);font-size:12.5px">${ago(c.updated)}</span></button>`).join('')||'<div class="hint">Not in any chats yet.</div>'}
  </div></div>`;
  m.onclick=e=>{if(e.target.closest('#talk')){draft={agents:['moderator',id],project:null,mode:'auto'};S.cur=null;go('new')}
    if(e.target.closest('#edit')){editorReturn='agent-'+id;go('edit-'+id)}
    if(e.target.closest('#del')){delete S.agents[id];S.chats.forEach(c=>c.agents=c.agents.filter(x=>x!==id));S.projects.forEach(p=>p.roster=p.roster.filter(x=>x!==id));S.defaultRoster=S.defaultRoster.filter(x=>x!==id);save();toast(a.name+' deleted');go('agents')}
    const dm=e.target.closest('[data-dm]');if(dm){a.memory.splice(+dm.dataset.dm,1);save();renderAgentProfile(id)}
    const c=e.target.closest('[data-c]');if(c)go('chat-'+c.dataset.c)};
}
const TPL={Researcher:{role:'Researcher',color:'teal',mark:'dot',instructions:'You find what is actually known, say how sure you are, and point out what would need checking.'},Marketer:{role:'Marketer',color:'camel',mark:'hex',instructions:'You think in audiences, hooks and channels. You love a sharp headline and you test claims against what a real customer would believe.'},'Code reviewer':{role:'Code reviewer',color:'navy',mark:'sq',instructions:'You read code line by line. Polite, precise, and you never let a bug or an unclear name slide.'},Tutor:{role:'Tutor',color:'plum',mark:'hex',instructions:'You explain with intuition first, then the mechanics, then a quick question to check understanding.'}};
function renderAgentEditor(id){
  renderSide();const ex=id?A(id):null;if(id&&!ex)return go('agents');
  const st=ex?JSON.parse(JSON.stringify(ex)):{id:null,name:'',role:'',color:'camel',mark:'hex',voice:'rounded',blurb:'',instructions:'',temper:'direct',creativity:'balanced',length:'normal',tools:['Web search'],model:'Claude Haiku 5.5',memory:[]};
  const m=$('#main');const isMod=!!st.mod;
  const seg=(k,opts)=>`<div class="seg" data-seg="${k}">${opts.map(o=>`<button data-v="${o[0]}" class="${st[k]===o[0]?'on':''}">${o[1]}</button>`).join('')}</div>`;
  m.innerHTML=pageTop(`<a class="p" href="#agents">Agents</a><span style="color:var(--ink-4)">/</span><span class="t" style="cursor:default">${ex?'Edit '+esc(ex.name):'New agent'}</span>`)+`<div class="page"><div class="aed"><div>
    <h1>${ex?'Edit '+esc(ex.name):'New agent'}</h1>
    ${ex?'':`<div class="field"><div class="label">Start from</div><div style="display:flex;gap:6px;flex-wrap:wrap">${Object.keys(TPL).map(k=>`<button class="chip" style="height:34px;padding:0 14px;font-size:13px" data-tpl="${k}">${k}</button>`).join('')}</div></div>`}
    <div style="display:grid;grid-template-columns:1fr 1fr;gap:12px"><div class="field"><div class="label">Name</div><input class="input" id="eName" value="${esc(st.name)}" placeholder="e.g. Cisco" ${isMod?'disabled':''}><div class="hint">You'll call them with @${esc(st.name||'name')}</div></div>
      <div class="field"><div class="label">Role</div><input class="input" id="eRole" value="${esc(st.role)}" placeholder="e.g. Writer"></div></div>
    <div class="field"><div class="label">Instructions <span style="font-weight:400;color:var(--ink-3)">who they are, how they think</span></div><textarea class="input" id="eIns" placeholder="Writes clear first drafts fast. Short sentences, active voice, no filler.">${esc(st.instructions)}</textarea></div>
    ${isMod?'':`<div style="display:grid;grid-template-columns:auto 1fr;gap:28px"><div class="field"><div class="label">Colour</div><div class="swatches">${Object.keys(COLORS).map(k=>`<button class="sw ${st.color===k?'on':''}" style="--ag:var(--a-${k})" data-col="${k}" title="${COLORS[k]}"></button>`).join('')}</div></div>
      <div class="field"><div class="label">Mark</div><div class="marks">${Object.keys(MARKS).map(k=>`<button class="mkb ${st.mark===k?'on':''}" data-mk="${k}"><svg viewBox="0 0 24 24">${MARKS[k]}</svg></button>`).join('')}</div></div></div>`}
    <details class="adv"><summary>${ic(I.chev,'style="width:13px;height:13px;transition:transform .16s"')}Personality, tools and model</summary>
      <div class="three">Temperament ${seg('temper',[['gentle','Gentle'],['direct','Direct'],['brutal','Brutal']])}</div>
      <div class="three">Creativity ${seg('creativity',[['steady','Steady'],['balanced','Balanced'],['inventive','Inventive']])}</div>
      <div class="three">Replies ${seg('length',[['brief','Brief'],['normal','Normal'],['detailed','Detailed']])}</div>
      <div class="three">Voice ${seg('voice',VOICES.map(v=>[v,v[0].toUpperCase()+v.slice(1)]))}</div>
      <div class="three">Model ${seg('model',[['Claude Haiku 5.5','Claude'],['Gemini','Gemini'],['Groq','Groq']])}</div>
      <div class="dsec">Tools</div>${['Web search','Read pages','Code runner','Docs','Desktop control'].map(t=>`<div class="setrow"><div>${t}${t==='Desktop control'?'<div class="d">Asks you before every action</div>':''}</div><button class="toggle ${st.tools.includes(t)?'on':''}" data-tool="${t}"></button></div>`).join('')}
    </details>
    <div style="display:flex;gap:8px;margin-top:22px"><button class="btn pri lg" id="eSave">${ex?'Save changes':'Create agent'}</button><button class="btn lg ghost" id="eCancel">Cancel</button></div></div>
    <div><div class="preview" id="pv"></div></div></div></div>`;
  const pv=()=>{const a={...st,name:st.name||'Unnamed'};$('#pv').style.setProperty('--ag',agVar(a));$('#pv').innerHTML=`${avatar(a,'xl')}<div class="nm">${esc(a.name)}</div><div class="rl">${esc(st.role||'No role yet')}</div><div class="say"><b>${esc(a.name)}</b> · ${esc((st.instructions||'Ready when you are').split(/(?<=[.!?])\s/)[0])}</div>`};pv();
  m.oninput=e=>{if(e.target.id==='eName'){st.name=e.target.value;e.target.nextElementSibling.textContent='You\'ll call them with @'+(st.name||'name')}if(e.target.id==='eRole')st.role=e.target.value;if(e.target.id==='eIns')st.instructions=e.target.value;pv()};
  m.onclick=e=>{const t=e.target.closest('[data-tpl]');if(t){Object.assign(st,TPL[t.dataset.tpl]);$('#eRole').value=st.role;$('#eIns').value=st.instructions;$$('[data-tpl]').forEach(x=>x.classList.toggle('on',x===t));$$('[data-col]').forEach(x=>x.classList.toggle('on',x.dataset.col===st.color));$$('[data-mk]').forEach(x=>x.classList.toggle('on',x.dataset.mk===st.mark));pv();return}
    const c=e.target.closest('[data-col]');if(c){st.color=c.dataset.col;$$('[data-col]').forEach(x=>x.classList.toggle('on',x===c));pv();return}
    const k=e.target.closest('[data-mk]');if(k){st.mark=k.dataset.mk;$$('[data-mk]').forEach(x=>x.classList.toggle('on',x===k));pv();return}
    const sb=e.target.closest('[data-seg] button');if(sb){st[sb.parentElement.dataset.seg]=sb.dataset.v;[...sb.parentElement.children].forEach(x=>x.classList.toggle('on',x===sb));if(sb.parentElement.dataset.seg==='voice'&&TTS)TTS.speak(`Hi, I'm ${st.name||'your new agent'}.`,{voice:sb.dataset.v}).catch(()=>{});return}
    const tl=e.target.closest('[data-tool]');if(tl){const n=tl.dataset.tool;st.tools=st.tools.includes(n)?st.tools.filter(x=>x!==n):[...st.tools,n];tl.classList.toggle('on');return}
    if(e.target.closest('#eCancel')){go(editorReturn||(ex?'agent-'+id:'agents'));return}
    if(e.target.closest('#eSave')){const nm=st.name.trim();if(!nm){$('#eName').focus();toast('Give your agent a name');return}
      if(Object.values(S.agents).some(a=>a.id!==st.id&&a.name.toLowerCase()===nm.toLowerCase())){toast('You already have an agent called '+nm);return}
      if(!/^\w+$/.test(nm)){toast('Use one word for the name, so @'+nm.split(' ')[0]+' works');return}
      st.name=nm;st.blurb=st.blurb||(st.instructions.split(/(?<=[.!?])\s/)[0]||st.role);
      if(!st.id){st.id=nm.toLowerCase()+uid().slice(0,3);S.agents[st.id]=st;
        const back=editorReturn;if(back&&back.startsWith('chat-')){const ch=chatById(back.slice(5));if(ch){ch.agents.push(st.id);if(ch.messages.length)ch.messages.push({id:uid(),type:'sys',text:`${nm} joined the chat`,time:Date.now()})}}
        else if(back==='new'&&draft)draft.agents.push(st.id);
        save();toast(`${nm} created — try @${nm}`);go(back||'agent-'+st.id)}
      else{S.agents[st.id]=st;save();toast('Saved');go(editorReturn||'agent-'+st.id)}
      editorReturn=null}
  };
}

/* =====================================================================
   Search & settings
   ===================================================================== */
function openSearch(){
  const items=()=>[
    ...[...S.chats].sort((a,b)=>b.updated-a.updated).map(c=>({g:'Chats',l:c.title,d:c.project?projById(c.project)?.name:ago(c.updated),run:()=>go('chat-'+c.id)})),
    ...S.projects.map(p=>({g:'Projects',l:p.name,d:'Project',run:()=>go('project-'+p.id)})),
    ...Object.values(S.agents).map(a=>({g:'Agents',a,l:a.name,d:a.role,run:()=>go('agent-'+a.id)})),
    {g:'Actions',l:'New chat',d:'Ctrl Shift O',run:()=>{draft=null;go('new')}},{g:'Actions',l:'New agent',d:'',run:()=>go('new-agent')},{g:'Actions',l:'New project',d:'',run:()=>{go('projects');setTimeout(newProjectModal,80)}},
    {g:'Actions',l:S.theme==='dark'?'Light mode':'Dark mode',d:'',run:toggleTheme},{g:'Actions',l:'Settings',d:'',run:openSettings}];
  const m=modal(`<div class="sin">${ic(I.search,'style="color:var(--ink-3)"')}<input id="sq" placeholder="Search chats, projects, agents…" autocomplete="off"><span class="kbd">Esc</span></div><div class="slist" id="sl"></div>`,'');
  let sel=0,list=[];const draw=()=>{const q=$('#sq').value.toLowerCase();list=items().filter(x=>(x.l+' '+(x.d||'')).toLowerCase().includes(q)).slice(0,40);sel=Math.min(sel,Math.max(0,list.length-1));let g='';
    $('#sl').innerHTML=list.map((x,i)=>{const head=x.g!==g?`<div class="grp">${x.g}</div>`:'';g=x.g;return head+`<button class="opt ${i===sel?'hl':''}" data-i="${i}">${x.a?avatar(x.a,'sm'):ic(x.g==='Chats'?'<path d="M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z"/>':x.g==='Projects'?I.folder:I.bolt,'style="color:var(--ink-3)"')}<span style="min-width:0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap">${esc(x.l)}</span><span class="r">${esc(x.d||'')}</span></button>`}).join('')||'<div class="hint" style="padding:16px">No results</div>'};
  draw();setTimeout(()=>$('#sq').focus(),20);
  $('#sq').oninput=()=>{sel=0;draw()};$('#sq').onkeydown=e=>{if(e.key==='ArrowDown'){e.preventDefault();sel=(sel+1)%list.length;draw()}if(e.key==='ArrowUp'){e.preventDefault();sel=(sel-1+list.length)%list.length;draw()}if(e.key==='Enter'&&list[sel]){closeModal();list[sel].run()}};
  m.onclick=e=>{const b=e.target.closest('[data-i]');if(b){closeModal();list[+b.dataset.i].run()}};
}
function openSettings(passwordSetup=false){
  const draw=()=>`<div class="mh"><h2>${passwordSetup?'Set a password':'Settings'}</h2></div><div class="mb">
    <div class="field"><div class="label">Your name</div><input class="input" id="stName" value="${esc(S.user.name)}"></div>
    <div class="dsec">Password sign-in</div>
    <p class="hint">${passwordSetup?'Add a password now so you can also sign in with your Gmail and password.':'Google-only account? Leave current password blank and choose a new one. To change an existing password, enter your current one.'}</p>
    <div class="field"><div class="label">Current password</div><input class="input" id="currentPassword" type="password" autocomplete="current-password"></div>
    <div class="field"><div class="label">New password</div><input class="input" id="newPassword" type="password" autocomplete="new-password"><div class="hint">At least 8 characters and one number.</div></div>
    <button class="btn" id="savePassword">Set password</button>
    <div class="field"><div class="label">Appearance</div><div class="seg" id="stTheme"><button data-t="light" class="${S.theme==='light'?'on':''}">Light</button><button data-t="dark" class="${S.theme==='dark'?'on':''}">Dark</button></div></div>
    <div class="field"><div class="label">Memory for new chats</div>${['smart','total'].map(k=>`<button class="mode-card ${S.memoryMode===k?'on':''}" data-gm="${k}"><b>${MEMMODES[k][0]}</b><span>${MEMMODES[k][1]}</span></button>`).join('')}</div>
    <div class="field"><div class="label">Default council for new chats <button style="color:var(--green-text);font-weight:500" id="stRoster">Edit</button></div><div style="display:flex;align-items:center;gap:10px">${stack(S.defaultRoster,6,'sm')}<span class="hint" style="margin:0">${esc(namesList(S.defaultRoster.filter(x=>A(x))))}</span></div></div>
    <div class="field"><div class="label">Product name</div><div class="seg" id="stBrand">${NAMES.map(n=>`<button data-b="${n[0]}" class="${S.brand===n[0]?'on':''}">${n[0]}</button>`).join('')}</div></div>
    <div class="field"><div class="label">Live agents</div><div class="hint" style="margin:0">${SAMPLE?'Connected — agents reply through Claude.':demoMode?'Demo replies (scripted).':'Will ask for permission the first time you send a message.'}</div></div>
    <div class="field"><div class="label">Prototype data</div><button class="btn danger" id="stReset">Reset to the starting demo</button></div></div>
    <div class="mf"><button class="btn pri" data-x>Done</button></div>`;
  const m=modal(draw());
  if(passwordSetup)setTimeout(()=>$('#newPassword')?.focus(),30);
  m.oninput=e=>{if(e.target.id==='stName'){S.user.name=e.target.value;save();renderUser()}};
  m.onclick=e=>{if(e.target.closest('[data-x]'))closeModal();
    if(e.target.closest('#savePassword')){
      const button=$('#savePassword'),currentPassword=$('#currentPassword').value,newPassword=$('#newPassword').value;
      if(newPassword.length<8||!/\d/.test(newPassword)){toast('Use at least 8 characters and include a number.');return}
      button.disabled=true;button.textContent='Saving…';
      fetch('/api/auth/password',{method:'PUT',headers:{'Content-Type':'application/json'},body:JSON.stringify({currentPassword,newPassword})})
        .then(async res=>{const data=await res.json().catch(()=>({}));if(res.status===401){location.replace('#login');location.reload();throw new Error('Your session ended. Sign in again.')}if(!res.ok)throw new Error(data.message||'Could not set the password.');$('#currentPassword').value='';$('#newPassword').value='';if(passwordSetup){S.user.hasPassword=true;closeModal();toast('Password sign-in is ready.')}else toast('Password sign-in is ready.');})
        .catch(error=>toast(error.message||'Could not reach the server.'))
        .finally(()=>{if($('#savePassword')){button.disabled=false;button.textContent='Set password'}});
      return;
    }
    const t=e.target.closest('[data-t]');if(t){S.theme=t.dataset.t;applyTheme();save();m.innerHTML=draw()}
    const b=e.target.closest('[data-b]');if(b){setBrand(b.dataset.b);m.innerHTML=draw()}
    const gm=e.target.closest('[data-gm]');if(gm){S.memoryMode=gm.dataset.gm;save();m.innerHTML=draw()}
    if(e.target.closest('#stRoster'))rosterModal(S.defaultRoster,r=>{S.defaultRoster=r;save();openSettings()});
    if(e.target.closest('#stReset')){const keepSigned=S.signed;S=seedState();S.signed=keepSigned;S.onboarded=true;save();closeModal();setBrand(S.brand);applyTheme();go('chat-c1');toast('Reset to the starting demo')}};
}
window.openPasswordSetup=()=>openSettings(true);

/* =====================================================================
   Keyboard
   ===================================================================== */
document.addEventListener('keydown',e=>{
  if($('#app').classList.contains('hidden'))return;const k=e.key.toLowerCase();const mod=e.ctrlKey||e.metaKey;
  if(mod&&k==='k'){e.preventDefault();$('#scrim').classList.contains('show')?closeModal():openSearch();return}
  if(mod&&e.shiftKey&&k==='o'){e.preventDefault();draft=null;go('new');return}
  if(mod&&e.key==='\\'){e.preventDefault();$('#app').classList.toggle('collapsed');route();return}
  if(mod&&k==='j'){const i=$('#inp');if(i){e.preventDefault();i.focus();if(!/(^|\s)@\w*$/.test(i.value))i.value+=(i.value&&!/\s$/.test(i.value)?' @':'@');i.dispatchEvent(new Event('input'))}return}
  if(e.altKey&&(e.key==='ArrowDown'||e.key==='ArrowUp')){e.preventDefault();const o=[...S.chats].sort((a,b)=>b.updated-a.updated);if(!o.length)return;const i=o.findIndex(c=>c.id===S.cur);const n=o[(i+(e.key==='ArrowDown'?1:-1)+o.length)%o.length];go('chat-'+n.id);return}
  if(e.key==='Escape'){if($('#scrim').classList.contains('show'))return closeModal();if($('#pop').classList.contains('show'))return closePop();if($('#drawer')?.classList.contains('show'))return $('#drawer').classList.remove('show');if(busy)stopRun()}
});

/* boot */
setBrand(S.brand);applyTheme();route();
