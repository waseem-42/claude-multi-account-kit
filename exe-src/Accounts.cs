// Finding, creating/updating and removing account profiles.
// An account is a folder %USERPROFILE%\.claude-<name> (its login), plus a desktop shortcut
// "Claude Code - <Pretty>.lnk" that runs claude-launcher.ps1 <name> <accent>.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.VisualBasic.FileIO;

class Account
{
    public string Name;          // lower case, the folder suffix
    public string Pretty;        // display name, keeps the capitals the user typed
    public string Letter;
    public string Color, Color2; // icon bottom / top colour as #RRGGBB, null if unknown
    public string Accent;        // launcher highlight colour
    public string IconPath, DesktopLnk, StartLnk;
    public bool SignedIn;
    public string ConfigDir { get { return Path.Combine(Accounts.Home, ".claude-" + Name); } }
}

class AccountSettings
{
    public string Typed;         // name as typed (capitals kept for the shortcut title)
    public string Letter, Color, Color2, Accent;
    public bool StartMenu;
}

static class Accounts
{
    public static readonly Regex ValidName = new Regex("^[A-Za-z0-9_-]+$");
    const string LnkPrefix = "Claude Code - ";

    public static string Home { get { return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } }
    public static string BinDir { get { return Path.Combine(Home, @".local\bin"); } }
    public static string IconDir { get { return Path.Combine(BinDir, "icons"); } }
    public static string LauncherPath { get { return Path.Combine(BinDir, "claude-launcher.ps1"); } }
    static string StateDir { get { return Path.Combine(Home, @".local\share\claude-launcher"); } }
    static string MetaDir { get { return Path.Combine(StateDir, "accounts"); } }
    static string DesktopDir { get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } }
    static string StartDir { get { return Environment.GetFolderPath(Environment.SpecialFolder.Programs); } }

    public static bool Exists(string name) { return Directory.Exists(Path.Combine(Home, ".claude-" + name.ToLowerInvariant())); }

    public static string NextFreeName()
    {
        for (int i = 1; ; i++) { string n = "account" + i; if (!Exists(n)) return n; }
    }

    public static string TitleCase(string lower) { return CultureInfo.CurrentCulture.TextInfo.ToTitleCase(lower); }

    // ---- Listing -------------------------------------------------------------------------------
    class Lnk { public string Path, Accent, Icon; }

    // Every "Claude Code - *.lnk" in a folder that runs the launcher, keyed by account name.
    static Dictionary<string, Lnk> ReadShortcuts(string folder)
    {
        var map = new Dictionary<string, Lnk>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return map;
        Type t = Type.GetTypeFromProgID("WScript.Shell");
        if (t == null) return map;
        dynamic shell = Activator.CreateInstance(t);
        foreach (string f in Directory.GetFiles(folder, LnkPrefix + "*.lnk"))
        {
            try
            {
                dynamic l = shell.CreateShortcut(f);     // reads the existing file, does not save
                string args = l.Arguments;
                var m = Regex.Match(args ?? "", "claude-launcher\\.ps1\"?\\s+([A-Za-z0-9_-]+)(?:\\s+([A-Za-z]+))?");
                if (!m.Success) continue;
                string icon = l.IconLocation ?? "";
                int comma = icon.LastIndexOf(',');
                if (comma > 0) icon = icon.Substring(0, comma);
                map[m.Groups[1].Value.ToLowerInvariant()] = new Lnk {
                    Path = f, Icon = Environment.ExpandEnvironmentVariables(icon),
                    Accent = m.Groups[2].Success ? m.Groups[2].Value : null };
            }
            catch { }
        }
        return map;
    }

    // Settings written by Add-ClaudeAccount.ps1 (accounts made by older versions have none).
    static Dictionary<string, string> ReadMeta(string name)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string f = Path.Combine(MetaDir, name + ".json");
        if (!File.Exists(f)) return d;
        try
        {
            string txt = File.ReadAllText(f);
            foreach (Match m in Regex.Matches(txt, "\"(\\w+)\"\\s*:\\s*(\"((?:[^\"\\\\]|\\\\.)*)\"|true|false)"))
                d[m.Groups[1].Value] = m.Groups[3].Success ? Regex.Unescape(m.Groups[3].Value) : m.Groups[2].Value;
        }
        catch { }
        return d;
    }

    static string Get(Dictionary<string, string> d, string key)
    {
        string v;
        return d.TryGetValue(key, out v) && v.Length > 0 ? v : null;
    }

    public static List<Account> List()
    {
        var desk = ReadShortcuts(DesktopDir);
        var start = ReadShortcuts(StartDir);
        var list = new List<Account>();
        foreach (string dir in Directory.GetDirectories(Home, ".claude-*"))
        {
            string name = Path.GetFileName(dir).Substring(".claude-".Length).ToLowerInvariant();
            if (!ValidName.IsMatch(name)) continue;
            var a = new Account { Name = name };
            Lnk d, s;
            desk.TryGetValue(name, out d);
            start.TryGetValue(name, out s);
            if (d != null) a.DesktopLnk = d.Path;
            if (s != null) a.StartLnk = s.Path;
            Lnk any = d ?? s;
            var meta = ReadMeta(name);

            a.Pretty = Get(meta, "Pretty");
            if (a.Pretty == null && any != null) a.Pretty = Path.GetFileNameWithoutExtension(any.Path).Substring(LnkPrefix.Length).Trim();
            if (string.IsNullOrEmpty(a.Pretty)) a.Pretty = TitleCase(name);

            a.Letter = Get(meta, "Letter") ?? a.Pretty.Substring(0, 1).ToUpperInvariant();
            a.Color = Get(meta, "Color");
            a.Color2 = Get(meta, "Color2");
            a.Accent = Get(meta, "Accent") ?? (any != null ? any.Accent : null);
            if (!IconArt.IsAccent(a.Accent)) a.Accent = null;

            string ico = any != null ? any.Icon : null;
            if (string.IsNullOrEmpty(ico) || !File.Exists(ico)) ico = Path.Combine(IconDir, "claude-" + name + ".ico");
            a.IconPath = File.Exists(ico) ? ico : null;

            a.SignedIn = File.Exists(Path.Combine(dir, ".credentials.json"));
            list.Add(a);
        }
        list.Sort((x, y) => string.Compare(x.Pretty, y.Pretty, StringComparison.CurrentCultureIgnoreCase));
        return list;
    }

    // ---- Creating / updating -------------------------------------------------------------------
    static void Extract(string resource, string target)
    {
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
        using (FileStream f = File.Create(target)) s.CopyTo(f);
    }

    public static void InstallLauncher()
    {
        Directory.CreateDirectory(BinDir);
        Extract("Launcher.ps1", LauncherPath);
    }

    static string Q(string s) { return "\"" + s + "\""; }

    // Runs the embedded Add-ClaudeAccount.ps1. Creates the account, or rebuilds its icon and shortcuts.
    public static void Save(AccountSettings st)
    {
        if (!ValidName.IsMatch(st.Typed)) throw new ArgumentException("Invalid account name.");
        string dir = Path.Combine(Path.GetTempPath(), "claude-account-kit");
        Directory.CreateDirectory(dir);
        string addScript = Path.Combine(dir, "Add-ClaudeAccount.ps1");
        Extract("AddAccount.ps1", addScript);
        Extract("Launcher.ps1", Path.Combine(dir, "claude-launcher.ps1"));
        // Always refresh the installed launcher so it matches this version of the kit.
        InstallLauncher();

        var args = new StringBuilder("-NoLogo -NoProfile -ExecutionPolicy Bypass -File " + Q(addScript));
        args.Append(" -Name ").Append(Q(st.Typed));
        if (!string.IsNullOrEmpty(st.Letter) && char.IsLetterOrDigit(st.Letter[0])) args.Append(" -Letter ").Append(Q(st.Letter.Substring(0, 1)));
        AddColor(args, "-Color", st.Color);
        AddColor(args, "-Color2", st.Color2);
        if (IconArt.IsAccent(st.Accent)) args.Append(" -Accent ").Append(st.Accent);
        if (st.StartMenu) args.Append(" -StartMenu");

        var psi = new ProcessStartInfo("powershell.exe", args.ToString())
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        string output, errors;
        int code;
        using (var p = Process.Start(psi))
        {
            var errTask = p.StandardError.ReadToEndAsync();
            output = p.StandardOutput.ReadToEnd();
            errors = errTask.Result;
            p.WaitForExit();
            code = p.ExitCode;
        }
        if (code != 0 || errors.Trim().Length > 0)
            throw new Exception((errors + "\n" + output).Trim());
    }

    static void AddColor(StringBuilder args, string flag, string hex)
    {
        if (hex != null && Regex.IsMatch(hex, "^#[0-9A-Fa-f]{6}$")) args.Append(' ').Append(flag).Append(' ').Append(Q(hex));
    }

    // After an edit, the shortcut title may have changed: drop the old .lnk files that no longer match.
    public static void DropStaleShortcuts(Account old, string typed)
    {
        string lower = typed.ToLowerInvariant();
        string pretty = typed != lower ? typed : TitleCase(lower);
        string file = LnkPrefix + pretty + ".lnk";
        foreach (string lnk in new[] { old.DesktopLnk, old.StartLnk })
            if (lnk != null && !string.Equals(Path.GetFileName(lnk), file, StringComparison.OrdinalIgnoreCase) && File.Exists(lnk))
                File.Delete(lnk);
    }

    // ---- Removing ------------------------------------------------------------------------------
    static bool IsInside(string file, string folder)
    {
        string f = Path.GetFullPath(file), d = Path.GetFullPath(folder).TrimEnd('\\') + "\\";
        return f.StartsWith(d, StringComparison.OrdinalIgnoreCase);
    }

    static void DeleteFile(string f) { if (f != null && File.Exists(f)) File.Delete(f); }

    public static void Remove(Account a, bool deleteLogin)
    {
        if (!Regex.IsMatch(a.Name ?? "", "^[a-z0-9_-]+$")) throw new ArgumentException("Invalid account name.");
        DeleteFile(a.DesktopLnk);
        DeleteFile(a.StartLnk);
        if (a.IconPath != null && IsInside(a.IconPath, IconDir)) DeleteFile(a.IconPath);
        DeleteFile(Path.Combine(MetaDir, a.Name + ".json"));
        DeleteFile(Path.Combine(StateDir, "recent-" + a.Name + ".txt"));
        if (deleteLogin)
        {
            string cfg = Path.Combine(Home, ".claude-" + a.Name);
            if (Directory.Exists(cfg))
                FileSystem.DeleteDirectory(cfg, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        }
    }
}
