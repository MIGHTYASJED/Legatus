using System.ComponentModel;
using System.Diagnostics;

namespace Legatus.Desktop;

/// <summary>
/// Opens apps on this computer for the agents. Only the apps listed here can be opened,
/// and only after you click "Allow" on the card in the chat.
/// </summary>
public static class DesktopActions
{
    // The names come from the chat card's command, e.g. desktop.open("vscode").
    private static readonly Dictionary<string, string> Programs = new(StringComparer.OrdinalIgnoreCase)
    {
        ["vscode"] = "code.cmd",    // VS Code's command-line launcher (added to PATH by its installer)
        ["visualstudio"] = "devenv",
        ["chrome"] = "chrome",
        ["notepad"] = "notepad",
        ["terminal"] = "wt",        // Windows Terminal
        ["ssms"] = "ssms",          // SQL Server Management Studio
        ["explorer"] = "explorer",
        ["folder"] = "explorer",
    };

    public static bool TryOpen(string app)
    {
        if (!Programs.TryGetValue(app, out string? program))
        {
            return false;
        }

        try
        {
            // UseShellExecute lets Windows find the program the same way the Run box (Win+R) does.
            // A .cmd launcher would flash a black console window, so that window is hidden.
            var start = new ProcessStartInfo(program) { UseShellExecute = true };
            if (program.EndsWith(".cmd"))
            {
                start.WindowStyle = ProcessWindowStyle.Hidden;
            }
            Process.Start(start);
            return true;
        }
        catch (Win32Exception)
        {
            return false;   // not installed on this computer
        }
    }
}
