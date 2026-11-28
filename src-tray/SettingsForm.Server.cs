using System.Drawing;
using System.IO;
using System.Net;
using System.Windows.Forms;

namespace LlamaSwapTray;

/// <summary>
/// "Server" tab (first tab) of the settings window: the server start flags — listen host,
/// port, config file picker; required fields are marked with a red "*". Apply persists
/// llama-swap-tray.json and sets ArgsChanged so the tray can restart the server with the
/// new args.
/// </summary>
internal sealed partial class SettingsForm
{
    private Label _reqHostLabel = null!;
    private Label _reqPortLabel = null!;
    private Label _reqConfigLabel = null!;
    private Label _serverNote = null!;

    private Panel BuildServerTab()
    {
        _hostBox = new TextBox { Width = 220, Text = _settings.ListenHost };
        _hostBoxHost = WrapEditor(_hostBox);
        _hostBoxHost.Size = new Size(222, 25); // the 220 px field plus the 1 px ring
        _portBox = new NumericUpDown { Minimum = 1, Maximum = 65535, Width = 100, Value = _settings.ListenPort };
        _configBox = new TextBox { Text = _settings.ConfigPath };
        _configBoxHost = WrapEditor(_configBox);
        _configBoxHost.Dock = DockStyle.Fill;
        // A TLP AutoSize row sized to a Dock=Fill child uses the child's Size.Height (not its
        // preferred size), so the height must be set here, not derived: the default 100 px is
        // what stretched this row into the tall blank gray box.
        _configBoxHost.Size = new Size(100, 25);
        var browse = MakeButton("Browse…", 80, 26, new Padding(0), OnBrowse);
        _serverNote = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(640, 0),
            Margin = new Padding(0, 8, 0, 0),
            Text = "Please refer to llama-swap repository on Github for proper configuration.",
        };

        _reqHostLabel = RequiredLabel("Host");
        _reqPortLabel = RequiredLabel("Port");
        _reqConfigLabel = RequiredLabel("Config file");
        // Flat 3-column table (label | field | Browse). No nested panels: a nested container
        // in an AutoSize row reports its default ~100 px size as preferred height, which
        // stretched the config field into the tall blank gray box.
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 5,
            Padding = new Padding(16),
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        for (int i = 0; i < 4; i++)
        {
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        }
        // Filler row: soaks up the window height so the fields stay compact at the top;
        // an all-AutoSize grid would stretch its rows and leave a blank box under the config field.
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.Controls.Add(_reqHostLabel, 0, 0);
        grid.Controls.Add(_hostBoxHost, 1, 0);
        grid.Controls.Add(_reqPortLabel, 0, 1);
        grid.Controls.Add(_portBox, 1, 1);
        grid.Controls.Add(_reqConfigLabel, 0, 2);
        grid.Controls.Add(_configBoxHost, 1, 2);
        grid.Controls.Add(browse, 2, 2);
        grid.SetColumnSpan(_serverNote, 3);
        grid.Controls.Add(_serverNote, 0, 3);

        var page = new Panel { Dock = DockStyle.Fill };
        page.Controls.Add(grid);
        return page;
    }

    /// <summary>A field label with a red "*" suffix marking the field as required.</summary>
    private static Label RequiredLabel(string text)
    {
        var l = new Label { Text = text + " *", AutoSize = true, Margin = new Padding(0, 0, 8, 0) };
        int textWidth = TextRenderer.MeasureText(text, l.Font).Width;
        l.Paint += (_, e) =>
        {
            TextRenderer.DrawText(e.Graphics, text, l.Font, Point.Empty, l.ForeColor, TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(e.Graphics, "*", l.Font, new Point(textWidth, 0), FormTheme.Accent, TextFormatFlags.NoPrefix);
        };
        return l;
    }

    private void OnBrowse(object? sender, EventArgs e)
    {
        string cur = CurrentConfigPath();
        var dlg = new OpenFileDialog
        {
            Title = "Select the server config file",
            Filter = "YAML config (*.yaml;*.yml)|*.yaml;*.yml|All files (*.*)|*.*",
            CheckFileExists = true,
        };
        string probe = cur.Length == 0 ? _settings.ConfigPath : cur;
        string dir = Path.GetDirectoryName(Path.GetFullPath(probe)) ?? "";
        dlg.InitialDirectory = dir.Length > 0 && Directory.Exists(dir) ? dir : _baseDir;
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            _configBox.Text = dlg.FileName;
        }
    }

    private void OnApply(object? sender, EventArgs e)
    {
        string host = _hostBox.Text.Trim();
        string config = CurrentConfigPath();
        if (host.Length == 0 || !IPAddress.TryParse(host, out _))
        {
            Warn("Host must be a valid IP address, e.g. 0.0.0.0 or 127.0.0.1.");
            return;
        }
        if (config.Length == 0)
        {
            Warn("Config file path is empty.");
            return;
        }
        if (!File.Exists(config))
        {
            Warn("Config file not found:\n" + config);
            return;
        }
        string fullConfig = Path.IsPathRooted(config)
            ? Path.GetFullPath(config)
            : Path.GetFullPath(Path.Combine(_baseDir, config));
        bool argsChanged =
            host != _settings.ListenHost
            || (int)_portBox.Value != _settings.ListenPort
            || _watchBox.Checked != _settings.WatchConfig
            || !string.Equals(fullConfig, _settings.ConfigPath, StringComparison.OrdinalIgnoreCase);
        _settings.ListenHost = host;
        _settings.ListenPort = (int)_portBox.Value;
        _settings.WatchConfig = _watchBox.Checked;
        _settings.ConfigPath = fullConfig;
        try
        {
            _settings.Save(_baseDir);
        }
        catch (Exception ex)
        {
            Warn("Could not save " + Config.AppSettingsFile + ":\n" + ex.Message);
            return;
        }
        _log.WriteLine("tray: settings applied: args=" + _settings.ServerArgs);
        Applied = true;
        ArgsChanged = argsChanged;
        Close();
    }
}
