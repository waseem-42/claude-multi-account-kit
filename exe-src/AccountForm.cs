// Add / Edit dialog: name, icon letter, colour (palette or custom), Start Menu option, live icon preview.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

class AccountForm : Form
{
    readonly Account editing;                     // null = adding a new account
    readonly TextBox nameBox = new TextBox();
    readonly TextBox letterBox = new TextBox();
    readonly PictureBox preview = new PictureBox();
    readonly List<Button> swatchButtons = new List<Button>();
    readonly Button customBtn = new Button();
    readonly CheckBox startMenu = new CheckBox();
    readonly Label titleHint = new Label();
    readonly Button okBtn = new Button();
    readonly Button cancelBtn = new Button();

    Color top, bottom;
    string accent;
    int swatch = -1;                              // index into IconArt.Palette, -1 = custom colour
    bool letterTouched, colorTouched, settingLetter, busy;

    public string SavedName { get; private set; }

    public AccountForm(Account edit)
    {
        editing = edit;
        Text = edit == null ? "Add a Claude account" : "Edit " + edit.Pretty;
        Icon = Program.AppIcon;
        Font = new Font("Segoe UI", 9.5f);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);

        // ---- Layout: labels | fields | preview -------------------------------------------------
        var grid = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        nameBox.Width = 240;
        nameBox.MaxLength = 40;
        letterBox.Width = 40;
        letterBox.MaxLength = 1;
        letterBox.CharacterCasing = CharacterCasing.Upper;
        letterBox.TextAlign = HorizontalAlignment.Center;

        var swatches = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        for (int i = 0; i < IconArt.Palette.Length; i++)
        {
            var sw = IconArt.Palette[i];
            int idx = i;
            var b = new Button
            {
                Size = new Size(34, 34), FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 0, 4, 0),
                Image = IconArt.Draw(24, null, sw.Top, sw.Bottom), TabStop = true
            };
            b.FlatAppearance.BorderSize = 2;
            b.Click += delegate { colorTouched = true; SetSwatch(idx, true); };
            swatchButtons.Add(b);
            swatches.Controls.Add(b);
        }
        customBtn.Text = "Custom…";
        customBtn.AutoSize = true;
        customBtn.Height = 34;
        customBtn.FlatStyle = FlatStyle.Flat;
        customBtn.FlatAppearance.BorderSize = 2;
        customBtn.Margin = new Padding(4, 0, 0, 0);
        customBtn.Click += delegate { PickCustom(); };
        swatches.Controls.Add(customBtn);

        startMenu.Text = "Also add it to the Start Menu";
        startMenu.AutoSize = true;

        preview.Size = new Size(96, 96);
        preview.Margin = new Padding(18, 4, 0, 0);

        titleHint.AutoSize = true;
        titleHint.ForeColor = SystemColors.GrayText;
        titleHint.Margin = new Padding(3, 10, 3, 12);

        grid.Controls.Add(FieldLabel("Name"), 0, 0);
        grid.Controls.Add(nameBox, 1, 0);
        grid.Controls.Add(preview, 2, 0);
        grid.SetRowSpan(preview, 4);
        grid.Controls.Add(FieldLabel("Icon letter"), 0, 1);
        grid.Controls.Add(letterBox, 1, 1);
        grid.Controls.Add(FieldLabel("Colour"), 0, 2);
        grid.Controls.Add(swatches, 1, 2);
        grid.Controls.Add(startMenu, 1, 3);
        grid.Controls.Add(titleHint, 0, 4);
        grid.SetColumnSpan(titleHint, 3);

        okBtn.Text = edit == null ? "Create" : "Save";
        okBtn.Size = new Size(90, 30);
        cancelBtn.Text = "Cancel";
        cancelBtn.Size = new Size(90, 30);
        cancelBtn.DialogResult = DialogResult.Cancel;
        okBtn.Click += OnOk;
        var row = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0) };
        row.Controls.Add(cancelBtn);
        row.Controls.Add(okBtn);
        grid.Controls.Add(row, 0, 5);
        grid.SetColumnSpan(row, 3);

        Controls.Add(grid);
        AcceptButton = okBtn;
        CancelButton = cancelBtn;

        // ---- Starting values ---------------------------------------------------------------------
        if (edit == null)
        {
            nameBox.Text = Accounts.NextFreeName();
            SetSwatch(IconArt.DefaultSwatch(nameBox.Text.ToLowerInvariant()), true);
            SetLetter(AutoLetter());
        }
        else
        {
            nameBox.Text = Accounts.ValidName.IsMatch(edit.Pretty) && edit.Pretty.ToLowerInvariant() == edit.Name ? edit.Pretty : edit.Name;
            nameBox.ReadOnly = true;      // renaming would mean moving the login folder
            nameBox.TabStop = false;
            SetLetter(edit.Letter);
            letterTouched = true;
            colorTouched = true;
            LoadColors(edit);
            startMenu.Checked = edit.StartLnk != null;
        }

        nameBox.TextChanged += delegate { OnNameChanged(); };
        nameBox.KeyPress += (s, e) => { if (!char.IsControl(e.KeyChar) && !IsNameChar(e.KeyChar)) { e.Handled = true; System.Media.SystemSounds.Beep.Play(); } };
        letterBox.KeyPress += (s, e) => { if (!char.IsControl(e.KeyChar) && !char.IsLetterOrDigit(e.KeyChar)) e.Handled = true; };
        letterBox.TextChanged += delegate
        {
            if (!settingLetter) letterTouched = letterBox.Text.Length > 0;   // emptied = follow the name again
            UpdatePreview();
        };
        letterBox.Enter += delegate { BeginInvoke((Action)letterBox.SelectAll); };
        Shown += delegate { var box = editing == null ? nameBox : letterBox; box.Focus(); box.SelectAll(); };
        FormClosing += (s, e) => { if (busy) e.Cancel = true; };
        UpdatePreview();
    }

    static Label FieldLabel(string text)
    {
        return new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 10, 8) };
    }

    static bool IsNameChar(char c) { return (c < 128 && char.IsLetterOrDigit(c)) || c == '-' || c == '_'; }

    string AutoLetter()
    {
        string n = nameBox.Text.Trim();
        return n.Length > 0 ? n.Substring(0, 1).ToUpperInvariant() : "";
    }

    void SetLetter(string l)
    {
        settingLetter = true;
        letterBox.Text = (l ?? "").ToUpperInvariant();
        settingLetter = false;
    }

    void OnNameChanged()
    {
        if (!letterTouched) SetLetter(AutoLetter());
        string lower = nameBox.Text.Trim().ToLowerInvariant();
        if (!colorTouched && editing == null && lower.Length > 0) SetSwatch(IconArt.DefaultSwatch(lower), true);
        UpdatePreview();
    }

    // Use the colours the account already has: saved settings, else read them from its icon file.
    void LoadColors(Account a)
    {
        Color b, t;
        if (IconArt.TryParse(a.Color, out b))
        {
            if (!IconArt.TryParse(a.Color2, out t)) t = IconArt.Lighter(b);
            int m = IconArt.MatchSwatch(t, b, 0);
            if (m >= 0) SetSwatch(m, false); else SetCustom(t, b, false);
        }
        else if (a.IconPath != null && IconArt.TrySample(a.IconPath, out t, out b))
        {
            int m = IconArt.MatchSwatch(t, b, 30);
            if (m >= 0) SetSwatch(m, false); else SetCustom(t, b, false);
        }
        else SetSwatch(IconArt.DefaultSwatch(a.Name), false);
        accent = IconArt.IsAccent(a.Accent) ? a.Accent : (swatch >= 0 ? IconArt.Palette[swatch].Accent : accent);
    }

    void SetSwatch(int i, bool takeAccent)
    {
        swatch = i;
        top = IconArt.Palette[i].Top;
        bottom = IconArt.Palette[i].Bottom;
        if (takeAccent || accent == null) accent = IconArt.Palette[i].Accent;
        UpdatePreview();
    }

    void SetCustom(Color t, Color b, bool takeAccent)
    {
        swatch = -1;
        top = t;
        bottom = b;
        if (takeAccent || accent == null) accent = IconArt.Palette[IconArt.NearestSwatch(b)].Accent;
        UpdatePreview();
    }

    void PickCustom()
    {
        using (var dlg = new ColorDialog { Color = bottom, FullOpen = true, AnyColor = true })
        {
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            Color c = Color.FromArgb(dlg.Color.R, dlg.Color.G, dlg.Color.B);
            colorTouched = true;
            SetCustom(IconArt.Lighter(c), c, true);
        }
    }

    void UpdatePreview()
    {
        if (preview == null || top.IsEmpty) return;
        var old = preview.Image;
        preview.Image = IconArt.Draw(96, letterBox.Text.Length > 0 ? letterBox.Text : AutoLetter(), top, bottom);
        if (old != null) old.Dispose();

        for (int i = 0; i < swatchButtons.Count; i++)
            swatchButtons[i].FlatAppearance.BorderColor = i == swatch ? SystemColors.Highlight : SystemColors.Control;
        customBtn.FlatAppearance.BorderColor = swatch < 0 ? SystemColors.Highlight : SystemColors.ControlDark;
        customBtn.BackColor = swatch < 0 ? bottom : SystemColors.Control;
        customBtn.ForeColor = swatch < 0 ? Color.White : SystemColors.ControlText;

        string typed = nameBox.Text.Trim();
        string lower = typed.ToLowerInvariant();
        string pretty = typed.Length == 0 ? "…" : typed != lower ? typed : Accounts.TitleCase(lower);
        titleHint.Text = "Desktop icon: \"Claude Code - " + pretty + "\".   Login is kept in %USERPROFILE%\\.claude-" + (lower.Length > 0 ? lower : "…");
    }

    async void OnOk(object sender, EventArgs e)
    {
        string typed = nameBox.Text.Trim();
        if (!Accounts.ValidName.IsMatch(typed))
        {
            Warn("Use only letters, numbers, - or _ (no spaces).");
            nameBox.Focus();
            return;
        }
        if (editing == null && Accounts.Exists(typed))
        {
            var r = MessageBox.Show(this, "\"" + typed + "\" already exists. Rebuild its icon with these settings? (its login is kept)\n\n" +
                "Choose No to pick another name.", Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) { DialogResult = DialogResult.Cancel; return; }
            if (r == DialogResult.No) { nameBox.Text = Accounts.NextFreeName(); nameBox.Focus(); nameBox.SelectAll(); return; }
        }

        var st = new AccountSettings
        {
            Typed = typed,
            Letter = letterBox.Text.Length > 0 ? letterBox.Text : AutoLetter(),
            Color = IconArt.Hex(bottom), Color2 = IconArt.Hex(top),
            Accent = accent, StartMenu = startMenu.Checked
        };
        SetBusy(true);
        try
        {
            await Task.Run(() => Accounts.Save(st));
            if (editing != null) Accounts.DropStaleShortcuts(editing, typed);
        }
        catch (Exception ex)
        {
            SetBusy(false);
            MessageBox.Show(this, "Could not save the account:\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        SetBusy(false);
        SavedName = typed.ToLowerInvariant();
        DialogResult = DialogResult.OK;
    }

    void SetBusy(bool on)
    {
        busy = on;
        UseWaitCursor = on;
        okBtn.Enabled = cancelBtn.Enabled = !on;
        okBtn.Text = on ? "Working…" : (editing == null ? "Create" : "Save");
    }

    void Warn(string msg) { MessageBox.Show(this, msg, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
}
