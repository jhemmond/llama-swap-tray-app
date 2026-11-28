using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace LlamaSwapTray;

/// <summary>
/// Tray application: NotifyIcon + right-click menu + 500ms watchdog.
/// Owns the ServerController lifecycle. All state changes happen on the UI thread.
/// Menu click handlers live in TrayApp.Handlers.cs.
/// </summary>
internal sealed partial class TrayApp : ApplicationContext
{
    private readonly string _baseDir;
    private readonly LogSink _log;
    private readonly AppSettings _settings;
    private readonly ServerController _server;
    private readonly NotifyIcon _tray;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _toggleItem;
    private readonly ToolStripMenuItem _pauseItem;
    private readonly ToolStripMenuItem _restartItem;
    private readonly PauseSync _pause;
    private readonly System.Windows.Forms.Timer _watchdog;
    private readonly ShutdownForm _shutdownForm;
    private readonly Dictionary<ServerState, Icon> _icons;
    private readonly Icon _pausedIcon;
    private readonly Bitmap _imgPlay;
    private readonly Bitmap _imgStop;
    private readonly Bitmap _imgPause;
    private ServerState? _lastUiState;
    private bool _exiting;

    public TrayApp(string baseDir)
    {
        _baseDir = baseDir;
        _log = new LogSink(Path.Combine(baseDir, Config.LogFile));
        _settings = AppSettings.Load(_baseDir, _log);
        _server = new ServerController(baseDir, _log);
        _log.WriteLine("tray: llama-swap-tray started");
        _log.WriteLine("tray: settings: args=" + _settings.ServerArgs);
        _server.StateChanged += ApplyStateUi;

        _icons = new Dictionary<ServerState, Icon>
        {
            [ServerState.Running] = TrayIcons.Create(TrayIcons.RunningColor),
            [ServerState.Starting] = TrayIcons.Create(TrayIcons.TransitionColor),
            [ServerState.Stopping] = TrayIcons.Create(TrayIcons.TransitionColor),
            [ServerState.Stopped] = TrayIcons.Create(TrayIcons.StoppedColor),
            [ServerState.Failed] = TrayIcons.Create(TrayIcons.StoppedColor),
        };
        _pausedIcon = TrayIcons.Create(TrayIcons.PausedColor);

        Color iconColor = MenuTheme.IsDark ? MenuTheme.IconColor : MenuIcons.Light;
        _imgPlay = MenuIcons.Play(iconColor);
        _imgStop = MenuIcons.Stop(iconColor);
        _imgPause = MenuIcons.Pause(iconColor);
        _toggleItem = new ToolStripMenuItem("Start server") { Image = _imgPlay };
        _toggleItem.Click += OnToggle;
        _restartItem = new ToolStripMenuItem("Restart") { Image = MenuIcons.Restart(iconColor) };
        _restartItem.Click += OnRestart;
        _pauseItem = new ToolStripMenuItem("Pause server") { Image = _imgPause };
        var openUi = new ToolStripMenuItem("Open UI") { Image = MenuIcons.OpenUi(iconColor) };
        openUi.Click += OnOpenUi;
        var settings = new ToolStripMenuItem("Settings…") { Image = MenuIcons.Settings(iconColor) };
        settings.Click += OnSettings;
        var exit = new ToolStripMenuItem("Exit") { Image = MenuIcons.Exit(iconColor) };
        exit.Click += OnExit;
        _menu = new ContextMenuStrip();
        _menu.Items.Add(openUi);
        _menu.Items.Add(_toggleItem);
        _menu.Items.Add(_pauseItem);
        _menu.Items.Add(_restartItem);
        _menu.Items.Add(settings);
        _menu.Items.Add(exit);
        MenuTheme.Apply(_menu);

        _tray = new NotifyIcon
        {
            Icon = _icons[ServerState.Stopped],
            Text = "stopped",
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _tray.DoubleClick += OnOpenUi;

        _watchdog = new System.Windows.Forms.Timer { Interval = 500 };
        _watchdog.Tick += OnTick;
        _watchdog.Start();

        _shutdownForm = new ShutdownForm();
        _shutdownForm.SessionEnding += () => OnExit(null, EventArgs.Empty);
        _shutdownForm.Show();

        _pause = new PauseSync(_log, _tray, _pauseItem, _settings, _shutdownForm.BeginUi);
        _pause.Changed += RefreshPauseUi;
        _pause.Changed += UpdatePauseItemIcon;
        _pauseItem.Click += (_, _) =>
        {
            if (_server.State is ServerState.Running)
            {
                _pause.Toggle();
            }
        };
        _menu.Opening += (_, _) => _pause.Sync();

        VerifyAndStart();
        ApplyStateUi();
    }

    private void OnTick(object? sender, EventArgs e)
    {
        try
        {
            _server.DetectUnexpectedExit();
            _server.MarkRunning(_settings.ListenAddress);
            ApplyStateUi();
        }
        catch (Exception ex)
        {
            _log.WriteLine("tray: watchdog error: " + ex.Message);
        }
    }

    private void ApplyStateUi()
    {
        ServerState s = _server.State;
        if (_lastUiState == s)
        {
            return;
        }
        _lastUiState = s;
        UpdateIconAndTooltip();
        bool starting = s is ServerState.Stopped or ServerState.Failed;
        _toggleItem.Text = starting ? "Start server" : "Stop server";
        SetItemImage(_toggleItem, starting ? _imgPlay : _imgStop);
        _toggleItem.Enabled = s is not ServerState.Stopping;
        _restartItem.Enabled = s is ServerState.Starting or ServerState.Running;
        _pauseItem.Enabled = s is ServerState.Running;
        switch (s)
        {
            case ServerState.Running:
                _tray.ShowBalloonTip(3000, "llama-swap", "Server is running on port " + _settings.ListenPort + ".", ToolTipIcon.Info);
                _pause.Sync();
                break;
            case ServerState.Failed:
                string code = _server.LastExitCode?.ToString() ?? "unknown";
                _tray.ShowBalloonTip(8000, "llama-swap",
                    "Server stopped unexpectedly (code " + code + "). See " + Config.LogFile + ".", ToolTipIcon.Error);
                break;
        }
        if (s is not ServerState.Running)
        {
            _pause.Reset();
        }
    }

    /// <summary>
    /// Applies the icon and hover text for a pause-state change while the server keeps running.
    /// </summary>
    private void RefreshPauseUi()
    {
        if (_server.State is ServerState.Running)
        {
            UpdateIconAndTooltip();
        }
    }

    /// <summary>Keeps the pause item's glyph in step with its label (Pause ⇄ Resume).</summary>
    private void UpdatePauseItemIcon()
    {
        SetItemImage(_pauseItem, _pause.IsPaused ? _imgPlay : _imgPause);
    }

    private static void SetItemImage(ToolStripMenuItem item, Image image)
    {
        if (item.Image == image)
        {
            return;
        }
        item.Image = image;
        item.Invalidate();
    }

    private void UpdateIconAndTooltip()
    {
        ServerState s = _server.State;
        bool paused = s == ServerState.Running && _pause.IsPaused;
        _tray.Icon = paused ? _pausedIcon : _icons[s];
        _tray.Text = (s, paused) switch
        {
            (ServerState.Running, true) => "Server Paused",
            (ServerState.Running, false) => "Running (port " + _settings.ListenPort + ")",
            (ServerState.Starting, _) => "starting…",
            (ServerState.Stopping, _) => "stopping…",
            (ServerState.Failed, _) => "stopped unexpectedly (see " + Config.LogFile + ")",
            _ => "stopped",
        };
    }

}
