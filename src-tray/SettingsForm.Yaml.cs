using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace LlamaSwapTray;

/// <summary>
/// "Config Editor" tab (second tab) of the settings window: views/edits the server yaml in
/// place. Save writes it to disk (a running server hot-reloads it within ~2 s when
/// --watch-config is enabled); Reload re-reads it from disk. "Apply Config Live:" toggles
/// --watch-config. Unsaved edits are flagged ("Unsaved changes" line + "*" in the title);
/// closing with unsaved edits prompts to save, discard, or keep the window open.
/// </summary>
internal sealed partial class SettingsForm
{
    private Panel BuildYamlTab()
    {
        // Not AutoSize: an AutoSize Label in this table stays at its default 100x23 size (the
        // path got cut off at "C:\User..."). The anchor stretches the width to the column; the
        // height is set to the wrapped text in SizeYamlPathLabel, so the full path always shows.
        _yamlPathLabel = new Label
        {
            AutoSize = false,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            Margin = new Padding(0, 0, 0, 4),
        };
        _watchBox = new CheckBox
        {
            Text = "Apply Config Live:",
            AutoSize = true,
            Checked = _settings.WatchConfig,
            Margin = new Padding(0, 0, 0, 4),
        };
        _yamlBox = new TextBox
        {
            Multiline = true,
            WordWrap = false,
            ScrollBars = ScrollBars.Both,
            AcceptsReturn = true,
            Font = new Font("Consolas", 9.5f),
        };
        // Without an all-sides anchor the TableLayoutPanel keeps the editor at its small
        // preferred size (the blank editor bug); anchored it fills the whole cell.
        _yamlBoxHost = WrapEditor(_yamlBox);
        _yamlBoxHost.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _saveBtn = MakeButton("Save", 80, 26, new Padding(0, 0, 8, 0), OnYamlSave);
        _reloadBtn = MakeButton("Reload", 80, 26, new Padding(0, 0, 8, 0), (_, _) => LoadYaml());
        _yamlStatus = new Label
        {
            AutoSize = false,
            AutoEllipsis = true,
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(12, 0, 0, 0),
        };
        // Flat table, no nested panels (a nested container in an AutoSize row reports its
        // default ~100 px size as preferred height and bloats that row). Columns are
        // Save | Reload | status, so the status line shares the buttons' row height and its
        // text centers against the 26 px buttons.
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 4,
            Padding = new Padding(12),
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // "Editing:" path (wraps if long)
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Apply Config Live
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // editor
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Save / Reload / status
        layout.SetColumnSpan(_yamlPathLabel, 3);
        layout.Controls.Add(_yamlPathLabel, 0, 0);
        layout.SetColumnSpan(_watchBox, 3);
        layout.Controls.Add(_watchBox, 0, 1);
        layout.SetColumnSpan(_yamlBoxHost, 3);
        layout.Controls.Add(_yamlBoxHost, 0, 2);
        layout.Controls.Add(_saveBtn, 0, 3);
        layout.Controls.Add(_reloadBtn, 1, 3);
        layout.Controls.Add(_yamlStatus, 2, 3);
        // After each layout pass the label has its real (column) width: refit its height to the
        // wrapped text so the AutoSize row above the editor is exactly as tall as needed.
        layout.Layout += (_, _) => SizeYamlPathLabel();

        var page = new Panel { Dock = DockStyle.Fill };
        page.Controls.Add(layout);
        return page;
    }

    private string CurrentConfigPath() => _configBox.Text.Trim();

    private void UpdateYamlPathLabel()
    {
        string path = CurrentConfigPath();
        _yamlPathLabel.Text = "Editing: " + (path.Length == 0 ? "(none set — set the path in the Server tab)" : path);
        SizeYamlPathLabel();
    }

    /// <summary>
    /// Sizes the path label to its wrapped text at the current width, so the whole path is
    /// visible (wrapped on extra lines when the window is narrow). Runs after the table layout
    /// has stretched the label to the column width; a no-op before the first layout.
    /// </summary>
    private void SizeYamlPathLabel()
    {
        int w = _yamlPathLabel.Width;
        if (w <= 0)
        {
            return;
        }
        Size size = TextRenderer.MeasureText(_yamlPathLabel.Text, _yamlPathLabel.Font, new Size(w, 0), TextFormatFlags.WordBreak);
        _yamlPathLabel.Height = size.Height;
    }

    private void LoadYaml()
    {
        string path = CurrentConfigPath();
        if (path.Length == 0)
        {
            _yamlBox.Text = "";
            _yamlLoadedContent = "";
            SetYamlStatus("No config file path set (Server tab).", true);
            return;
        }
        try
        {
            _yamlBox.Text = _yamlLoadedContent = File.ReadAllText(path);
            SetYamlStatus("", false); // the path already shows in the "Editing:" line
        }
        catch (Exception ex)
        {
            _yamlBox.Text = "";
            _yamlLoadedContent = "";
            SetYamlStatus("Could not read " + path + ": " + ex.Message, true);
        }
    }

    private void OnYamlSave(object? sender, EventArgs e) => TrySaveYaml();

    /// <summary>Writes the editor content to the config file. False, with the error shown, when it cannot.</summary>
    private bool TrySaveYaml()
    {
        string path = CurrentConfigPath();
        if (path.Length == 0)
        {
            SetYamlStatus("No config file path set (Server tab).", true);
            return false;
        }
        try
        {
            string dir = Path.GetDirectoryName(Path.GetFullPath(path)) ?? "";
            if (dir.Length > 0)
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllText(path, _yamlBox.Text);
            _yamlLoadedContent = _yamlBox.Text;
            SetYamlStatus("Saved: " + path + (_settings.WatchConfig ? "  (the running server hot-reloads it within a few seconds)" : ""), false);
            _log.WriteLine("tray: settings: yaml saved: " + path);
            return true;
        }
        catch (Exception ex)
        {
            SetYamlStatus("Could not save " + path + ": " + ex.Message, true);
            _log.WriteLine("tray: settings: yaml save failed: " + ex.Message);
            return false;
        }
    }

    private bool IsYamlDirty() => _yamlBox.Text != _yamlLoadedContent;

    private void RefreshYamlUi()
    {
        bool dirty = IsYamlDirty();
        string text = _yamlStatusBase;
        if (dirty)
        {
            text = text.Length == 0 ? "● Unsaved changes" : text + "  (unsaved changes)";
        }
        _yamlStatus.Text = text;
        _yamlStatus.ForeColor = _yamlStatusError ? FormTheme.Error
            : dirty ? FormTheme.Accent
            : (_dark ? FormTheme.Muted : Color.FromArgb(0x44, 0x44, 0x44));
        Text = TitleBase + (dirty ? " *" : "");
    }

    private void SetYamlStatus(string message, bool isError)
    {
        _yamlStatusBase = message;
        _yamlStatusError = isError;
        RefreshYamlUi();
    }

    /// <summary>Never silently discards unsaved config edits: save, discard, or keep the window open.</summary>
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_forceClose && IsYamlDirty())
        {
            DialogResult r = MessageBox.Show(this,
                "The config editor has unsaved changes. Save them before closing?",
                TitleBase, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
            if (r == DialogResult.Cancel)
            {
                e.Cancel = true;
            }
            else
            {
                _forceClose = true;
                if (r == DialogResult.Yes && !TrySaveYaml())
                {
                    e.Cancel = true; // saving failed; keep the window open with the error shown
                    _forceClose = false;
                }
            }
        }
        base.OnFormClosing(e);
    }
}
