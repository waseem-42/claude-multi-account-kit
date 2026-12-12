// Main window: every account with its icon, login state and shortcuts. Add / Open / Edit / Remove.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

class ManagerForm : Form
{
    readonly ListView list = new ListView();
    readonly ImageList images = new ImageList();
    readonly Button addBtn, openBtn, editBtn, removeBtn, folderBtn;
    List<Account> accounts = new List<Account>();

    public ManagerForm()
    {
        Text = Program.AppName;
        Icon = Program.AppIcon;
        Font = new Font("Segoe UI", 9.5f);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(760, 400);
        MinimumSize = new Size(640, 320);

        images.ColorDepth = ColorDepth.Depth32Bit;
        images.ImageSize = new Size(32, 32);

        list.View = View.Details;
        list.FullRowSelect = true;
        list.MultiSelect = false;
        list.HideSelection = false;
        list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        list.SmallImageList = images;
        list.Dock = DockStyle.Fill;
        list.Columns.Add("Account", 160);
        list.Columns.Add("Signed in", 200);
        list.Columns.Add("Shortcuts", 180);
        list.SelectedIndexChanged += delegate { UpdateButtons(); };
        list.ItemActivate += delegate { OpenSelected(); };          // double-click or Enter
        list.KeyDown += (s, e) => { if (e.KeyCode == Keys.Delete) RemoveSelected(); if (e.KeyCode == Keys.F5) Reload(null); };
        list.Resize += delegate { if (list.Columns.Count > 0) list.Columns[list.Columns.Count - 1].Width = -2; };

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, Margin = new Padding(8, 0, 0, 0)
        };
        addBtn = MakeButton(buttons, "Add account…", delegate { AddAccount(); });
        openBtn = MakeButton(buttons, "Open", delegate { OpenSelected(); });
        editBtn = MakeButton(buttons, "Edit icon…", delegate { EditSelected(); });
        removeBtn = MakeButton(buttons, "Remove…", delegate { RemoveSelected(); });
        folderBtn = MakeButton(buttons, "Show login folder", delegate { ShowFolder(); });
        var projBtn = MakeButton(buttons, "Project folders…", delegate { using (var f = new ProjectFoldersForm()) f.ShowDialog(this); });
        addBtn.Margin = new Padding(0, 0, 0, 14);
        removeBtn.Margin = new Padding(0, 14, 0, 3);
        projBtn.Margin = new Padding(0, 14, 0, 3);

        var hint = new Label
        {
            AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(0, 8, 0, 0),
            Text = "Double-click an account to open it. For a new account: open it, pick \"General chat\", type /login " +
                   "and sign in with the account that belongs to that icon."
        };
        hint.MaximumSize = new Size(640, 0);

        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Padding = new Padding(12) };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(list, 0, 0);
        table.Controls.Add(buttons, 1, 0);
        table.Controls.Add(hint, 0, 1);
        table.SetColumnSpan(hint, 2);
        Controls.Add(table);

        Shown += delegate
        {
            Reload(null);
            if (accounts.Count == 0) AddAccount();
        };
    }

    static Button MakeButton(Control parent, string text, EventHandler click)
    {
        var b = new Button { Text = text, Size = new Size(160, 32), Margin = new Padding(0, 0, 0, 3) };
        b.Click += click;
        parent.Controls.Add(b);
        return b;
    }

    Account Selected
    {
        get { return list.SelectedItems.Count > 0 ? (Account)list.SelectedItems[0].Tag : null; }
    }

    void UpdateButtons()
    {
        bool any = Selected != null;
        openBtn.Enabled = editBtn.Enabled = removeBtn.Enabled = folderBtn.Enabled = any;
    }

    void Reload(string select)
    {
        if (select == null && Selected != null) select = Selected.Name;
        try { accounts = Accounts.List(); }
        catch (Exception ex) { Error("Could not read the accounts:\n\n" + ex.Message); accounts = new List<Account>(); }

        list.BeginUpdate();
        list.Items.Clear();
        var old = new List<Image>();
        foreach (Image img in images.Images) old.Add(img);
        images.Images.Clear();
        foreach (var img in old) img.Dispose();

        foreach (var a in accounts)
        {
            Bitmap bmp = a.IconPath != null ? IconArt.LoadIco(a.IconPath, 32) : null;
            if (bmp == null) bmp = IconArt.Draw(32, a.Letter, Color.Silver, Color.Gray);
            images.Images.Add(bmp);

            var it = new ListViewItem(a.Pretty, images.Images.Count - 1) { Tag = a, UseItemStyleForSubItems = false };
            var signed = it.SubItems.Add(a.SignedIn ? "Yes" : "Not yet (open it, type /login)");
            if (!a.SignedIn) signed.ForeColor = Color.DarkOrange;
            var parts = new List<string>();
            if (a.DesktopLnk != null) parts.Add("Desktop");
            if (a.StartLnk != null) parts.Add("Start Menu");
            var sc = it.SubItems.Add(parts.Count > 0 ? string.Join(" + ", parts) : "Missing (Edit icon fixes it)");
            if (parts.Count == 0) sc.ForeColor = Color.Firebrick;
            list.Items.Add(it);
            if (a.Name == select) { it.Selected = true; it.Focused = true; }
        }
        if (list.SelectedItems.Count == 0 && list.Items.Count > 0) list.Items[0].Selected = true;
        list.Columns[2].Width = -2;                                  // fill the rest of the row
        list.EndUpdate();
        if (list.SelectedItems.Count > 0) list.SelectedItems[0].EnsureVisible();
        UpdateButtons();
    }

    // ---- Actions -------------------------------------------------------------------------------
    void AddAccount()
    {
        string name;
        using (var f = new AccountForm(null))
        {
            if (f.ShowDialog(this) != DialogResult.OK) return;
            name = f.SavedName;
        }
        Reload(name);
        var a = accounts.Find(x => x.Name == name);
        if (a == null) return;
        var r = MessageBox.Show(this,
            "Done! A new icon \"Claude Code - " + a.Pretty + "\" is on your desktop.\n\n" +
            "Open it now? Pick \"General chat\", then type /login and sign in with the account for this icon.",
            Program.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Information);
        if (r == DialogResult.Yes) Open(a);
    }

    void OpenSelected() { if (Selected != null) Open(Selected); }

    void Open(Account a)
    {
        try
        {
            string lnk = a.DesktopLnk != null && File.Exists(a.DesktopLnk) ? a.DesktopLnk
                       : a.StartLnk != null && File.Exists(a.StartLnk) ? a.StartLnk : null;
            if (lnk != null)
            {
                Process.Start(new ProcessStartInfo(lnk) { UseShellExecute = true });
                return;
            }
            // No shortcut: run the launcher directly.
            if (!File.Exists(Accounts.LauncherPath)) Accounts.InstallLauncher();
            Process.Start(new ProcessStartInfo("powershell.exe",
                "-NoLogo -NoProfile -ExecutionPolicy Bypass -File \"" + Accounts.LauncherPath + "\" " + a.Name +
                (a.Accent != null ? " " + a.Accent : ""))
                { UseShellExecute = true, WorkingDirectory = Accounts.Home });
        }
        catch (Exception ex) { Error("Could not open " + a.Pretty + ":\n\n" + ex.Message); }
    }

    void EditSelected()
    {
        var a = Selected;
        if (a == null) return;
        using (var f = new AccountForm(a))
            if (f.ShowDialog(this) != DialogResult.OK) return;
        Reload(a.Name);
    }

    void RemoveSelected()
    {
        var a = Selected;
        if (a == null) return;
        bool deleteLogin;
        if (!ConfirmRemove(a, out deleteLogin)) return;
        try { Accounts.Remove(a, deleteLogin); }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error("Could not remove everything for " + a.Pretty + ":\n\n" + ex.Message); }
        Reload(null);
    }

    void ShowFolder()
    {
        var a = Selected;
        if (a == null) return;
        if (Directory.Exists(a.ConfigDir)) Process.Start("explorer.exe", "\"" + a.ConfigDir + "\"");
    }

    bool ConfirmRemove(Account a, out bool deleteLogin)
    {
        using (var f = new Form
        {
            Text = "Remove " + a.Pretty, Icon = Program.AppIcon, Font = Font,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
            StartPosition = FormStartPosition.CenterParent, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(12)
        })
        {
            var panel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
            panel.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(420, 0), Margin = new Padding(0, 0, 0, 10),
                Text = "Remove \"" + a.Pretty + "\"?\n\nThis deletes its desktop and Start Menu icons."
            });
            var box = new CheckBox
            {
                AutoSize = true, MaximumSize = new Size(420, 0), Margin = new Padding(0, 0, 0, 4),
                Text = "Also delete its login and chat history (" + Path.GetFileName(a.ConfigDir) + " goes to the Recycle Bin)"
            };
            panel.Controls.Add(box);
            panel.Controls.Add(new Label
            {
                AutoSize = true, MaximumSize = new Size(420, 0), ForeColor = SystemColors.GrayText, Margin = new Padding(18, 0, 0, 12),
                Text = "Close any open Claude Code window for this account first."
            });
            var row = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Width = 420 };
            var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Size = new Size(90, 30) };
            var ok = new Button { Text = "Remove", DialogResult = DialogResult.OK, Size = new Size(90, 30) };
            row.Controls.Add(cancel);
            row.Controls.Add(ok);
            panel.Controls.Add(row);
            f.Controls.Add(panel);
            f.AcceptButton = ok; f.CancelButton = cancel;
            f.Shown += delegate { cancel.Focus(); };
            bool yes = f.ShowDialog(this) == DialogResult.OK;
            deleteLogin = yes && box.Checked;
            return yes;
        }
    }

    void Error(string msg) { MessageBox.Show(this, msg, Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error); }
}
