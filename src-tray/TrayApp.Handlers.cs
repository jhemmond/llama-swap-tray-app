using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace LlamaSwapTray;

/// <summary>Tray menu click handlers (second part of TrayApp).</summary>
internal sealed partial class TrayApp : ApplicationContext
{
    private void VerifyAndStart()
    {
        TryStart();
    }

    /// <summary>Checks the required files and starts the server with the configured args.</summary>
    private bool TryStart()
    {
        string exe = Path.Combine(_baseDir, Config.ServerExe);
        var missing = new List<string>();
        if (!File.Exists(exe)) missing.Add(exe);
        if (!File.Exists(_settings.ConfigPath)) missing.Add(_settings.ConfigPath);
        if (missing.Count > 0)
        {
            _log.WriteLine("tray: missing files: " + string.Join(", ", missing));
            _tray.ShowBalloonTip(8000, "llama-swap-tray",
                "Required files missing — not starting:\n" + string.Join("\n", missing), ToolTipIcon.Error);
            return false;
        }
        _server.Start(_settings.ServerArgs);
        return true;
    }

    private void OnToggle(object? sender, EventArgs e)
    {
        try
        {
            ServerState s = _server.State;
            if (s is ServerState.Stopped or ServerState.Failed)
            {
                TryStart();
            }
            else if (s is ServerState.Starting or ServerState.Running)
            {
                _server.Stop();
            }
            ApplyStateUi();
        }
        catch (Exception ex)
        {
            _log.WriteLine("tray: toggle error: " + ex.Message);
        }
    }

    private void OnRestart(object? sender, EventArgs e)
    {
        try
        {
            if (_server.State is not (ServerState.Starting or ServerState.Running))
            {
                return;
            }
            _server.Stop();
            TryStart();
            ApplyStateUi();
        }
        catch (Exception ex)
        {
            _log.WriteLine("tray: restart error: " + ex.Message);
        }
    }

    private void OnSettings(object? sender, EventArgs e)
    {
        try
        {
            using var form = new SettingsForm(_baseDir, _settings, _log);
            form.ShowDialog();
            if (!form.Applied)
            {
                return;
            }
            if (form.ArgsChanged && _server.State is ServerState.Running or ServerState.Starting)
            {
                _server.Stop();
                TryStart();
                _tray.ShowBalloonTip(4000, "llama-swap",
                    "Server restarted with new settings (port " + _settings.ListenPort + ").", ToolTipIcon.Info);
            }
            else if (form.ArgsChanged)
            {
                _log.WriteLine("tray: settings saved; new server args apply on next start");
            }
            else
            {
                _log.WriteLine("tray: settings saved (server args unchanged)");
            }
            ApplyStateUi();
        }
        catch (Exception ex)
        {
            _log.WriteLine("tray: settings error: " + ex.Message);
        }
    }

    private void OnOpenUi(object? sender, EventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(_settings.UiUrl) { UseShellExecute = true });
        }
        catch (Exception)
        {
        }
    }

    private void OnExit(object? sender, EventArgs e)
    {
        if (_exiting)
        {
            return;
        }
        _exiting = true;
        _log.WriteLine("tray: exiting");
        _watchdog.Stop();
        _tray.Visible = false;
        try
        {
            _server.Stop();
        }
        catch (Exception ex)
        {
            _log.WriteLine("tray: stop error: " + ex.Message);
        }
        finally
        {
            _log.Dispose();
        }
        ExitThread();
    }
}
