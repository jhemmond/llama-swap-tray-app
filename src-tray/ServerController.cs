using System.Diagnostics;
using System.IO;
using System.Text;

namespace LlamaSwapTray;

public enum ServerState
{
    Stopped,
    Starting,
    Running,
    Stopping,
    Failed,
}

/// <summary>
/// Owns the llama-swap.exe child process: windowless start, output capture to a LogSink,
/// and full process-tree kill on stop. Call from a single thread only.
/// </summary>
internal sealed class ServerController
{
    private readonly string _baseDir;
    private readonly LogSink _log;
    private Process? _proc;

    public ServerController(string baseDir, LogSink log)
    {
        _baseDir = baseDir;
        _log = log;
    }

    public ServerState State { get; private set; } = ServerState.Stopped;
    public int? LastExitCode { get; private set; }
    public event Action? StateChanged;

    public int? Pid
    {
        get
        {
            Process? p = _proc;
            if (p is null)
            {
                return null;
            }
            try
            {
                return p.HasExited ? null : p.Id;
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }
    }

    public bool ProcessIsAlive
    {
        get
        {
            Process? p = _proc;
            if (p is null)
            {
                return false;
            }
            try
            {
                return !p.HasExited;
            }
            catch (InvalidOperationException)
            {
                return true;
            }
        }
    }

    public void Start(string args)
    {
        if (State is ServerState.Starting or ServerState.Running or ServerState.Stopping)
        {
            return;
        }
        var psi = new ProcessStartInfo
        {
            FileName = Path.Combine(_baseDir, Config.ServerExe),
            Arguments = args,
            WorkingDirectory = _baseDir,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        Process proc;
        try
        {
            proc = Process.Start(psi)!;
        }
        catch (Exception ex)
        {
            _log.WriteLine("tray: failed to start " + Config.ServerExe + ": " + ex.Message);
            State = ServerState.Failed;
            LastExitCode = null;
            StateChanged?.Invoke();
            return;
        }
        _proc = proc;
        proc.OutputDataReceived += (_, e) => _log.WriteLine(e.Data);
        proc.ErrorDataReceived += (_, e) => _log.WriteLine(e.Data);
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();
        _log.WriteLine("tray: started " + Config.ServerExe + " pid=" + proc.Id + " args=" + args);
        State = ServerState.Starting;
        StateChanged?.Invoke();
    }

    /// <summary>Watchdog: flip Starting -> Running once the port answers.</summary>
    public void MarkRunning(string listenAddress)
    {
        if (State is ServerState.Starting && Net.PortListening(listenAddress))
        {
            State = ServerState.Running;
            _log.WriteLine("tray: server is listening on " + listenAddress);
            StateChanged?.Invoke();
        }
    }

    /// <summary>Watchdog: detect an exit we did not request.</summary>
    public void DetectUnexpectedExit()
    {
        if (State is not (ServerState.Starting or ServerState.Running))
        {
            return;
        }
        Process? proc = _proc;
        bool exited;
        if (proc is null)
        {
            exited = true;
        }
        else
        {
            try
            {
                exited = proc.HasExited;
            }
            catch (Exception)
            {
                exited = true;
            }
        }
        if (exited)
        {
            State = ServerState.Failed;
            LastExitCode = SafeExitCode(proc);
            _log.WriteLine("tray: server exited unexpectedly code=" + LastExitCode);
            StateChanged?.Invoke();
        }
    }

    /// <summary>Stop the server and kill its whole process tree. Blocks until dead (bounded).</summary>
    public void Stop()
    {
        var proc = _proc;
        _proc = null;
        if (proc is null)
        {
            State = ServerState.Stopped;
            StateChanged?.Invoke();
            return;
        }
        State = ServerState.Stopping;
        StateChanged?.Invoke();
        bool hasExited;
        try
        {
            hasExited = proc.HasExited;
        }
        catch (Exception)
        {
            hasExited = true;
        }
        if (!hasExited)
        {
            TryKill(proc);
        }
        try
        {
            proc.WaitForExit();
        }
        catch (Exception)
        {
        }
        _log.WriteLine("tray: server stopped code=" + SafeExitCode(proc));
        State = ServerState.Stopped;
        StateChanged?.Invoke();
    }

    private static int? SafeExitCode(Process? proc)
    {
        try
        {
            return proc?.HasExited == true ? proc!.ExitCode : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static void TryKill(Process proc)
    {
        try
        {
            proc.Kill(entireProcessTree: true);
        }
        catch (Exception)
        {
            // .NET tree-kill failed (access rights); taskkill below covers it.
        }
        KillTree(proc.Id);
    }

    public static void KillTree(int pid)
    {
        try
        {
            var psi = new ProcessStartInfo("taskkill.exe", "/F /T /PID " + pid)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using var t = Process.Start(psi);
            if (t is null)
            {
                return;
            }
            t.StandardOutput.ReadToEnd();
            t.StandardError.ReadToEnd();
            if (!t.WaitForExit(5000))
            {
                try
                {
                    t.Kill();
                }
                catch (Exception)
                {
                }
            }
        }
        catch (Exception)
        {
        }
    }
}
