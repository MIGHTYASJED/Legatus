using System.IO;    // WPF projects leave System.IO out of the implicit usings
using System.Net;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;

namespace Legatus.Desktop;

/// <summary>
/// The desktop window. It shows the Legatus server's page in a WebView2 browser and adds
/// two things a normal browser can't do: it allows the microphone without asking, and it
/// opens apps on this computer when you click "Allow" on a desktop-control card.
/// </summary>
public partial class MainWindow : Window
{
    private readonly Uri _serverUrl = ReadServerUrl();

    public MainWindow()
    {
        InitializeComponent();
        Loaded += async (_, _) => await StartBrowserAsync();
    }

    private async Task StartBrowserAsync()
    {
        try
        {
            // Keep the browser's data (sign-in cookie, saved state) in the user's AppData folder.
            string dataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Legatus", "WebView2");
            CoreWebView2Environment environment = await CoreWebView2Environment.CreateAsync(null, dataFolder);
            await Browser.EnsureCoreWebView2Async(environment);
        }
        catch (WebView2RuntimeNotFoundException)
        {
            MessageBox.Show(
                "Legatus needs the Microsoft Edge WebView2 Runtime.\n\nInstall it from https://developer.microsoft.com/microsoft-edge/webview2/ and start Legatus again.",
                "Legatus", MessageBoxButton.OK, MessageBoxImage.Error);
            Close();
            return;
        }

        CoreWebView2 web = Browser.CoreWebView2;
        web.PermissionRequested += OnPermissionRequested;
        web.WebMessageReceived += OnWebMessageReceived;
        web.NavigationCompleted += OnNavigationCompleted;
        web.Navigate(_serverUrl.ToString());
    }

    /// <summary>The microphone is allowed for the Legatus page only.</summary>
    private void OnPermissionRequested(object? sender, CoreWebView2PermissionRequestedEventArgs e)
    {
        if (e.PermissionKind == CoreWebView2PermissionKind.Microphone && IsLegatusPage(e.Uri))
        {
            e.State = CoreWebView2PermissionState.Allow;
        }
    }

    /// <summary>Messages from bridge.js. Only "open-app" exists: { type: "open-app", app: "vscode" }.</summary>
    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!IsLegatusPage(e.Source))
        {
            return;
        }

        using JsonDocument message = JsonDocument.Parse(e.WebMessageAsJson);
        JsonElement root = message.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("type", out JsonElement type) || type.ValueKind != JsonValueKind.String
            || type.GetString() != "open-app"
            || !root.TryGetProperty("app", out JsonElement app) || app.ValueKind != JsonValueKind.String)
        {
            return;
        }

        string appName = app.GetString() ?? "";
        if (!DesktopActions.TryOpen(appName))
        {
            Browser.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(new { type = "open-app-failed", app = appName }));
        }
    }

    /// <summary>If the server isn't running, show a short explanation instead of a browser error.</summary>
    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (e.IsSuccess || e.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled)
        {
            return;
        }

        string url = WebUtility.HtmlEncode(_serverUrl.ToString());
        Browser.CoreWebView2.NavigateToString($"""
            <html><body style="font-family:Segoe UI,sans-serif;background:#F6F2E9;color:#1D1B17;display:grid;place-items:center;height:100vh;margin:0">
              <div style="max-width:440px">
                <h2 style="font-weight:500">Can't reach the Legatus server</h2>
                <p>Start it first: open a terminal in <code>src/Legatus.Server</code> and run <code>dotnet run</code>.</p>
                <p>This window is looking for it at <code>{url}</code> (change that in <code>appsettings.json</code>).</p>
                <p><a href="{url}">Try again</a></p>
              </div>
            </body></html>
            """);
    }

    private bool IsLegatusPage(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out Uri? uri)
        && Uri.Compare(uri, _serverUrl, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0;

    /// <summary>Reads "ServerUrl" from appsettings.json next to the .exe (default: http://localhost:5080).</summary>
    private static Uri ReadServerUrl()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        if (File.Exists(path))
        {
            using JsonDocument settings = JsonDocument.Parse(File.ReadAllText(path));
            if (settings.RootElement.TryGetProperty("ServerUrl", out JsonElement value)
                && Uri.TryCreate(value.GetString(), UriKind.Absolute, out Uri? url))
            {
                return url;
            }
        }
        return new Uri("http://localhost:5080");
    }
}
