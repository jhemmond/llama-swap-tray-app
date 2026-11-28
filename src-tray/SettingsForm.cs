using System.Drawing;
using System.Windows.Forms;

namespace LlamaSwapTray;

/// <summary>
/// Modal settings window, opened from the tray "Settings…" menu item.
/// Tab "Server" (first): the server start flags — listen host, port, config file picker;
/// required fields are marked with a red "*" (see SettingsForm.Server).
/// Tab "Config Editor" (second): views/edits the server yaml in place, with Save/Reload,
/// the "Apply Config Live:" (--watch-config) checkbox, and the unsaved-changes flag
/// (see SettingsForm.Yaml).
/// Tab "Log" (third): read-only live view of llama-swap.log (the combined tray + server
/// output), with a "Follow latest:" pin (see SettingsForm.Log).
/// The window is resizable and maximizable (full-screen config editing) and, when the system
/// is in dark mode, dark-themed with the tray menu colors (FormTheme follows MenuTheme).
/// The tab strip is two flat buttons (not a TabControl) so it can render in the menu colors.
/// </summary>
internal sealed partial class SettingsForm : Form
{
    private readonly string _baseDir;
    private readonly AppSettings _settings;
    private readonly LogSink _log;
    private readonly bool _dark;
    private TextBox _hostBox = null!;
    private NumericUpDown _portBox = null!;
    private CheckBox _watchBox = null!;
    private TextBox _configBox = null!;
    private Label _yamlPathLabel = null!;
    private TextBox _yamlBox = null!;
    private Panel _yamlBoxHost = null!;
    private Panel _configBoxHost = null!;
    private Panel _hostBoxHost = null!;
    private Label _yamlStatus = null!;
    private Panel _tabYamlPage = null!;
    private Panel _tabServerPage = null!;
    private Panel _tabLogPage = null!;
    private Button _tabYamlBtn = null!;
    private Button _tabServerBtn = null!;
    private Button _tabLogBtn = null!;
    private Panel _tabLine = null!;
    private Button _saveBtn = null!;
    private Button _reloadBtn = null!;
    private Button _cancelBtn = null!;
    private Button _applyBtn = null!;
    private string _yamlStatusBase = "";
    private bool _yamlStatusError;
    private string _yamlLoadedContent = "";
    private bool _forceClose;
    private int _tabIndex;

    private const string TitleBase = "llama-swap — Settings";

    /// <summary>True when Apply saved the settings.</summary>
    public bool Applied { get; private set; }

    /// <summary>True when Apply changed the server start args (host, port, watch-config, config file).</summary>
    public bool ArgsChanged { get; private set; }

    /// <summary>Bounds of a control relative to the form's client area (layout check for --settings-test).</summary>
    internal Rectangle BoundsInForm(Control c)
    {
        Point c0 = c.PointToScreen(Point.Empty);
        Point f0 = PointToScreen(Point.Empty);
        return new Rectangle(c0.X - f0.X, c0.Y - f0.Y, c.Width, c.Height);
    }

    /// <summary>Screen point at the center of the "Config Editor" tab button.</summary>
    internal Point TabYamlCenterScreen() => _tabYamlBtn.PointToScreen(new Point(_tabYamlBtn.Width / 2, _tabYamlBtn.Height / 2));
    /// <summary>Screen point at the center of the Cancel button.</summary>
    internal Point CancelCenterScreen() => _cancelBtn.PointToScreen(new Point(_cancelBtn.Width / 2, _cancelBtn.Height / 2));

    /// <summary>Bounds of the yaml editor (layout check for --settings-test).</summary>
    internal Rectangle YamlBoxBounds => BoundsInForm(_yamlBox);
    /// <summary>Bounds of the Save button (layout check for --settings-test).</summary>
    internal Rectangle SaveButtonBounds => _saveBtn.Bounds;
    /// <summary>Bounds of the Reload button (layout check for --settings-test).</summary>
    internal Rectangle ReloadButtonBounds => _reloadBtn.Bounds;
    /// <summary>Bounds of the Cancel button (layout check for --settings-test).</summary>
    internal Rectangle CancelButtonBounds => _cancelBtn.Bounds;
    /// <summary>Bounds of the Apply button (layout check for --settings-test).</summary>
    internal Rectangle ApplyButtonBounds => _applyBtn.Bounds;
    /// <summary>Reference to the "Editing:" label (layout check for --settings-test).</summary>
    internal Label YamlLabelControl => _yamlPathLabel;
    /// <summary>Reference to the config file box (layout check for --settings-test).</summary>
    internal TextBox ConfigBoxControl => _configBox;
    /// <summary>Bounds of the config-file field frame on the Server tab (layout check for --settings-test).</summary>
    internal Rectangle ConfigBoxHostBounds => BoundsInForm(_configBoxHost);
    /// <summary>Bounds of the note label on the Server tab (layout check for --settings-test).</summary>
    internal Rectangle ServerNoteBounds => BoundsInForm(_serverNote);
    /// <summary>Text of the note label on the Server tab (check for --settings-test).</summary>
    internal string ServerNoteText => _serverNote.Text;
    /// <summary>Text of the "Apply Config Live:" checkbox (check for --settings-test).</summary>
    internal string ApplyLiveLabel => _watchBox.Text;
    /// <summary>True when Host/Port/Config file labels all carry the required-field "*".</summary>
    internal bool ServerRequiredLabelsMarked()
        => _reqHostLabel.Text == "Host *" && _reqPortLabel.Text == "Port *" && _reqConfigLabel.Text == "Config file *";
    /// <summary>Reference to the Save button (layout check for --settings-test).</summary>
    internal Button SaveButtonControl => _saveBtn;
    /// <summary>Reference to the Reload button (layout check for --settings-test).</summary>
    internal Button ReloadButtonControl => _reloadBtn;
    /// <summary>Reference to the Cancel button (layout check for --settings-test).</summary>
    internal Button CancelButtonControl => _cancelBtn;
    /// <summary>Reference to the Apply button (layout check for --settings-test).</summary>
    internal Button ApplyButtonControl => _applyBtn;
    /// <summary>Bounds of the frame around the yaml editor (layout check for --settings-test).</summary>
    internal Rectangle YamlBoxHostBounds => BoundsInForm(_yamlBoxHost);

    public SettingsForm(string baseDir, AppSettings settings, LogSink log, bool forceDark = false, string? logPath = null)
    {
        _baseDir = baseDir;
        _settings = settings;
        _log = log;
        _dark = forceDark || FormTheme.IsActive;
        _logPath = logPath ?? Path.Combine(_baseDir, Config.LogFile);

        Text = TitleBase;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimizeBox = true;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(720, 540);
        MinimumSize = new Size(560, 400);

        _tabYamlPage = BuildYamlTab();
        _tabServerPage = BuildServerTab();
        _tabLogPage = BuildLogTab();

        _tabServerBtn = MakeTabButton("Server", 0);
        _tabYamlBtn = MakeTabButton("Config Editor", 1);
        _tabLogBtn = MakeTabButton("Log", 2);
        var tabs = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 28,
            Padding = new Padding(10, 0, 10, 0),
        };
        tabs.Controls.Add(_tabServerBtn);
        tabs.Controls.Add(_tabYamlBtn);
        tabs.Controls.Add(_tabLogBtn);
        _tabLine = new Panel { Dock = DockStyle.Bottom, Height = 1 };
        var header = new Panel { Dock = DockStyle.Top, Height = 29 };
        header.Controls.Add(tabs);
        header.Controls.Add(_tabLine);

        var content = new Panel { Dock = DockStyle.Fill };
        content.Controls.Add(_tabYamlPage);
        content.Controls.Add(_tabServerPage);
        content.Controls.Add(_tabLogPage);

        // Cancel/Apply sit directly in the root table (a nested panel here would report its
        // default ~100 px size as preferred height and eat the tab space): the empty percent
        // column pushes them to the right edge, and both share one AutoSize row, so their tops
        // always match.
        _applyBtn = MakeButton("Apply", 90, 28, new Padding(8, 0, 0, 8), OnApply);
        _cancelBtn = MakeButton("Cancel", 90, 28, new Padding(8, 0, 0, 8), (_, _) => Close());

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 3,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.SetColumnSpan(header, 3);
        root.Controls.Add(header, 0, 0);
        root.SetColumnSpan(content, 3);
        root.Controls.Add(content, 0, 1);
        root.Controls.Add(_cancelBtn, 1, 2);
        root.Controls.Add(_applyBtn, 2, 2);
        Controls.Add(root);

        _configBox.TextChanged += (_, _) => UpdateYamlPathLabel();
        _yamlBox.TextChanged += (_, _) => RefreshYamlUi();

        if (_dark)
        {
            FormTheme.Apply(this);
        }
        // Frame and separator colors, set after Apply so the recursive background repaint
        // does not paint them over.
        _tabLine.BackColor = _dark ? FormTheme.Border : SystemColors.ControlDark;
        _yamlBoxHost.BackColor = _dark ? FormTheme.Border : SystemColors.ControlDark;
        _configBoxHost.BackColor = _dark ? FormTheme.Border : SystemColors.ControlDark;
        _logBoxHost.BackColor = _dark ? FormTheme.Border : SystemColors.ControlDark;
        SelectTab(1); // open on the Config Editor tab
        LoadYaml();
        UpdateYamlPathLabel();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (_dark)
        {
            FormTheme.SetDarkTitleBar(this);
        }
    }

    private Button MakeButton(string text, int width, int height, Padding margin, EventHandler onClick)
    {
        var b = new Button
        {
            Text = text,
            Width = width,
            Height = height,
            Margin = margin,
            FlatStyle = FlatStyle.Flat,
        };
        b.FlatAppearance.BorderSize = 0;
        b.Click += onClick;
        if (_dark)
        {
            FormTheme.StyleButton(b);
        }
        return b;
    }

    private Button MakeTabButton(string text, int index)
    {
        var b = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            Height = 28,
            Width = TextRenderer.MeasureText(text, Font).Width + 28,
            Margin = new Padding(0, 0, 6, 0),
        };
        b.FlatAppearance.BorderSize = 0;
        b.Click += (_, _) => SelectTab(index);
        if (_dark)
        {
            // Hover renders like the tray menu's hover row.
            b.MouseEnter += (_, _) =>
            {
                if (index != _tabIndex)
                {
                    b.BackColor = FormTheme.Hover;
                    b.ForeColor = FormTheme.TextOnHover;
                }
            };
            b.MouseLeave += (_, _) => StyleTab(b, index);
        }
        return b;
    }

    /// <summary>Selects a tab (0 = Server, 1 = Config Editor, 2 = Log). Internal for --settings-test.</summary>
    internal void SelectTab(int index)
    {
        _tabIndex = index;
        _tabServerPage.Visible = index == 0;
        _tabYamlPage.Visible = index == 1;
        _tabLogPage.Visible = index == 2;
        StyleTab(_tabServerBtn, 0);
        StyleTab(_tabYamlBtn, 1);
        StyleTab(_tabLogBtn, 2);
        if (index == 2 && _followBox.Checked)
        {
            ScrollLogToEnd();
        }
    }

    private void StyleTab(Button b, int index)
    {
        bool selected = index == _tabIndex;
        if (_dark)
        {
            b.BackColor = selected ? FormTheme.Hover : FormTheme.Background;
            b.ForeColor = selected ? FormTheme.TextOnHover : FormTheme.Text;
        }
        else
        {
            b.BackColor = selected ? SystemColors.Control : SystemColors.ControlDark;
            b.ForeColor = SystemColors.ControlText;
        }
    }

    /// <summary>
    /// A 1 px ring host for a borderless editor. Unlike a plain Panel it reports the editor's
    /// preferred size: a plain Panel reports its own default (100x100) size, which stretched
    /// every TableLayoutPanel AutoSize row that contained one into a tall blank box.
    /// </summary>
    private sealed class EditorHost : Panel
    {
        private readonly Control _content;

        public EditorHost(Control content)
        {
            _content = content;
            Padding = new Padding(1);
            Controls.Add(content);
        }

        public override Size GetPreferredSize(Size constrainingSize)
        {
            Size p = _content.PreferredSize;
            if (_content.Height > p.Height)
            {
                p = new Size(p.Width, _content.Height);
            }
            return new Size(p.Width + Padding.Horizontal, p.Height + Padding.Vertical);
        }
    }

    /// <summary>
    /// Hosts a borderless text box in a 1 px ring: the native TextBox border renders light and
    /// looks wrong on the dark theme, so the frame is drawn with the theme's border color.
    /// </summary>
    private static EditorHost WrapEditor(TextBox box)
    {
        box.BorderStyle = BorderStyle.None;
        box.Dock = DockStyle.Fill;
        return new EditorHost(box);
    }

    private void Warn(string message)
    {
        MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
