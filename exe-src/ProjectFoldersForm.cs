// "Project folders..." dialog: which folders the launcher lists projects from, shared by all accounts.
// Saved to %USERPROFILE%\.local\share\claude-launcher\settings.json, which claude-launcher.ps1 reads.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

static class LauncherSettings
{
    public static string FilePath { get { return Path.Combine(Accounts.Home, @".local\share\claude-launcher\settings.json"); } }
    public static string DefaultRoot { get { return Path.Combine(Accounts.Home, "ClaudeProjects"); } }

    public static void Load(out List<string> folders, out string general)
    {
        folders = new List<string>();
        general = "";
        try
        {
            if (File.Exists(FilePath))
            {
                var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(FilePath));
                object v;
                if (d.TryGetValue("ProjectFolders", out v) && v is IEnumerable && !(v is string))
                    foreach (object o in (IEnumerable)v) { string s = Convert.ToString(o).Trim(); if (s.Length > 0) folders.Add(s); }
                else if (v is string && ((string)v).Trim().Length > 0) folders.Add(((string)v).Trim());
                if (d.TryGetValue("GeneralChatFolder", out v) && v != null) general = Convert.ToString(v).Trim();
            }
        }
        catch { }
        if (folders.Count == 0) folders.Add(DefaultRoot);
    }

    static string J(string s) { return new JavaScriptSerializer().Serialize(s); }

    public static void Save(IList<string> folders, string general)
    {
        var sb = new StringBuilder("{\r\n  \"ProjectFolders\": [");
        for (int i = 0; i < folders.Count; i++) sb.Append(i == 0 ? "\r\n    " : ",\r\n    ").Append(J(folders[i]));
        sb.Append("\r\n  ],\r\n  \"GeneralChatFolder\": ").Append(J(general ?? "")).Append("\r\n}\r\n");
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
        File.WriteAllText(FilePath, sb.ToString(), new UTF8Encoding(false));
    }
}

class ProjectFoldersForm : Form
{
    readonly ListBox list = new ListBox();
    readonly TextBox generalBox = new TextBox();
    readonly Button addBtn, removeBtn, upBtn;

    public ProjectFoldersForm()
    {
        Text = "Project folders";
        Icon = Program.AppIcon;
        Font = new Font("Segoe UI", 9.5f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);

        var grid = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var intro = new Label
        {
            AutoSize = true, MaximumSize = new Size(520, 0), Margin = new Padding(3, 0, 3, 8),
            Text = "Every account's menu lists the folders inside these folders as projects. " +
                   "\"+ New project\" creates its folder in the first one."
        };
        grid.Controls.Add(intro, 0, 0);
        grid.SetColumnSpan(intro, 2);

        list.Size = new Size(400, 130);
        list.IntegralHeight = false;
        list.HorizontalScrollbar = true;
        list.SelectedIndexChanged += delegate { UpdateButtons(); };
        grid.Controls.Add(list, 0, 1);

        var side = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = new Padding(8, 0, 0, 0) };
        addBtn = SideButton(side, "Add folder…", delegate { AddFolder(); });
        removeBtn = SideButton(side, "Remove", delegate { if (list.SelectedIndex >= 0) { int i = list.SelectedIndex; list.Items.RemoveAt(i); if (list.Items.Count > 0) list.SelectedIndex = Math.Min(i, list.Items.Count - 1); UpdateButtons(); } });
        upBtn = SideButton(side, "Move to top", delegate { int i = list.SelectedIndex; if (i > 0) { object o = list.Items[i]; list.Items.RemoveAt(i); list.Items.Insert(0, o); list.SelectedIndex = 0; } });
        grid.Controls.Add(side, 1, 1);

        var genLabel = new Label { AutoSize = true, Text = "\"General chat\" runs in (leave empty to use the first folder):", Margin = new Padding(3, 14, 3, 4) };
        grid.Controls.Add(genLabel, 0, 2);
        grid.SetColumnSpan(genLabel, 2);
        generalBox.Width = 400;
        grid.Controls.Add(generalBox, 0, 3);
        var browse = new Button { Text = "Browse…", Size = new Size(120, 28), Margin = new Padding(8, 0, 0, 0) };
        browse.Click += delegate { string p = Browse(generalBox.Text); if (p != null) generalBox.Text = p; };
        grid.Controls.Add(browse, 1, 3);

        var ok = new Button { Text = "Save", Size = new Size(90, 30) };
        var cancel = new Button { Text = "Cancel", Size = new Size(90, 30), DialogResult = DialogResult.Cancel };
        ok.Click += delegate { OnSave(); };
        var row = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 16, 0, 0) };
        row.Controls.Add(cancel);
        row.Controls.Add(ok);
        grid.Controls.Add(row, 0, 4);
        grid.SetColumnSpan(row, 2);

        Controls.Add(grid);
        AcceptButton = ok;
        CancelButton = cancel;

        List<string> folders; string general;
        LauncherSettings.Load(out folders, out general);
        foreach (var f in folders) list.Items.Add(f);
        generalBox.Text = general;
        if (list.Items.Count > 0) list.SelectedIndex = 0;
        UpdateButtons();
    }

    static Button SideButton(Control parent, string text, EventHandler click)
    {
        var b = new Button { Text = text, Size = new Size(120, 30), Margin = new Padding(0, 0, 0, 4) };
        b.Click += click;
        parent.Controls.Add(b);
        return b;
    }

    void UpdateButtons()
    {
        removeBtn.Enabled = list.SelectedIndex >= 0;
        upBtn.Enabled = list.SelectedIndex > 0;
    }

    string Browse(string start)
    {
        using (var dlg = new FolderBrowserDialog { Description = "Pick a folder", ShowNewFolderButton = true })
        {
            if (!string.IsNullOrEmpty(start) && Directory.Exists(start)) dlg.SelectedPath = start;
            return dlg.ShowDialog(this) == DialogResult.OK ? dlg.SelectedPath : null;
        }
    }

    void AddFolder()
    {
        string p = Browse(list.SelectedItem as string);
        if (p == null) return;
        foreach (string f in list.Items)
            if (string.Equals(f.TrimEnd('\\'), p.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return;
        list.Items.Add(p);
        list.SelectedIndex = list.Items.Count - 1;
    }

    void OnSave()
    {
        if (list.Items.Count == 0)
        {
            MessageBox.Show(this, "Add at least one folder.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var folders = new List<string>();
        foreach (string f in list.Items) folders.Add(f);
        try { LauncherSettings.Save(folders, generalBox.Text.Trim()); }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Could not save:\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        DialogResult = DialogResult.OK;
    }
}
