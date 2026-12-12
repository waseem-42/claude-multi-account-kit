// New Claude Account.exe - manage Claude Code profiles: one desktop icon + separate login per account.
// Embeds Add-ClaudeAccount.ps1 and claude-launcher.ps1, so the .exe works on its own.
// Build: see build.ps1 next to this file.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

static class Program
{
    public const string AppName = "Claude Code Accounts";
    static Icon appIcon;
    public static Icon AppIcon
    {
        get
        {
            if (appIcon == null)
                try { appIcon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); } catch { }
            return appIcon;
        }
    }

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try
        {
            if (!EnsureClaude()) return;
            Application.Run(new ManagerForm());
        }
        catch (Exception ex)
        {
            MessageBox.Show("Something went wrong:\n\n" + ex.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // Make sure Claude Code is installed (offer to install it if not).
    static bool EnsureClaude()
    {
        if (FindClaude() != null) return true;
        var r = MessageBox.Show("Claude Code is not installed on this PC.\n\nInstall it now? (needs internet)",
            AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (r != DialogResult.Yes) return false;
        var p = Process.Start(new ProcessStartInfo("powershell.exe",
            "-NoProfile -ExecutionPolicy Bypass -Command \"irm https://claude.ai/install.ps1 | iex; Write-Host; Read-Host 'Press Enter to continue'\"")
            { UseShellExecute = false });
        p.WaitForExit();
        if (FindClaude() != null) return true;
        MessageBox.Show("Claude Code still was not found. Install it from https://claude.com/claude-code and run this again.",
            AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    static string FindClaude()
    {
        string[] candidates = {
            Path.Combine(Accounts.Home, @".local\bin\claude.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WinGet\Links\claude.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"npm\claude.cmd")
        };
        foreach (var c in candidates) if (File.Exists(c)) return c;
        string path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var d in path.Split(';'))
        {
            if (d.Trim().Length == 0) continue;
            foreach (var ext in new[] { ".exe", ".cmd" })
            {
                try { string f = Path.Combine(d.Trim(), "claude" + ext); if (File.Exists(f)) return f; } catch { }
            }
        }
        return null;
    }
}
