using System.Windows.Forms;

namespace LlamaSwapTray;

/// <summary>
/// Tracks the server's inference pause state (mostlygeek/llama-swap#1273): syncs it from the
/// SSE /api/events stream, toggles it via POST /api/models/pause|resume, and keeps the menu
/// item label ("Pause server" / "Resume server") in sync. Call from the UI thread.
/// </summary>
internal sealed class PauseSync
{
    private readonly LogSink _log;
    private readonly NotifyIcon _tray;
    private readonly ToolStripMenuItem _item;
    private readonly AppSettings _settings;
    private readonly Action<Action> _runOnUi;
    private bool _paused;
    private int _version;

    /// <summary>Whether inference is currently paused. Safe to read from any thread.</summary>
    public bool IsPaused => Volatile.Read(ref _paused);

    /// <summary>Raised on the UI thread whenever the tracked pause state changes.</summary>
    public event Action? Changed;

    public PauseSync(LogSink log, NotifyIcon tray, ToolStripMenuItem item, AppSettings settings, Action<Action> runOnUi)
    {
        _log = log;
        _tray = tray;
        _item = item;
        _settings = settings;
        _runOnUi = runOnUi;
    }

    /// <summary>Reads the current pause state from the server in the background and refreshes the label.</summary>
    public void Sync()
    {
        int version = Interlocked.Increment(ref _version);
        Task.Run(() =>
        {
            bool? paused = Net.GetPauseState(_settings.EventsUrl);
            if (paused is null)
            {
                _log.WriteLine("tray: pause state sync: unknown");
                return;
            }
            try
            {
                _runOnUi(() =>
                {
                    if (version != Volatile.Read(ref _version))
                    {
                        return; // a toggle won the race; its response is authoritative
                    }
                    _log.WriteLine("tray: pause state sync: paused=" + paused.Value);
                    SetPaused(paused.Value);
                });
            }
            catch (Exception)
            {
                // app is shutting down
            }
        });
    }

    /// <summary>POSTs /api/models/pause or /api/models/resume depending on the current state.</summary>
    public async void Toggle()
    {
        try
        {
            bool pausing = !_paused;
            (int status, string body) = await Task.Run(() => Net.HttpPost(pausing ? _settings.PauseUrl : _settings.ResumeUrl));
            _log.WriteLine("tray: " + (pausing ? "pause" : "resume") + " status=" + status + " body=" + body);
            Interlocked.Increment(ref _version);
            if (status is < 200 or >= 300)
            {
                _tray.ShowBalloonTip(5000, "llama-swap",
                    (pausing ? "Pause" : "Resume") + " failed (HTTP " + status + "). See " + Config.LogFile + ".", ToolTipIcon.Error);
                return;
            }
            SetPaused(Net.ParsePaused(body) ?? pausing);
            _tray.ShowBalloonTip(3000, "llama-swap",
                _paused ? "Inference paused — local models unloaded." : "Inference resumed.", ToolTipIcon.Info);
        }
        catch (Exception ex)
        {
            _log.WriteLine("tray: pause/resume error: " + ex.Message);
            _tray.ShowBalloonTip(5000, "llama-swap", "Server not reachable — pause/resume failed.", ToolTipIcon.Error);
        }
    }

    /// <summary>Clears the tracked pause state: a started or restarted server is always unpaused.</summary>
    public void Reset()
    {
        SetPaused(false);
    }

    private void SetPaused(bool paused)
    {
        bool changed = Volatile.Read(ref _paused) != paused;
        Volatile.Write(ref _paused, paused);
        UpdateItem();
        if (changed)
        {
            Changed?.Invoke();
        }
    }

    private void UpdateItem()
    {
        _item.Text = _paused ? "Resume server" : "Pause server";
    }
}
