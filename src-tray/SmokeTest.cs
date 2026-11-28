using System.IO;
using System.Threading;

namespace LlamaSwapTray;

/// <summary>
/// Headless end-to-end check: start the real server on a test port, verify it listens,
/// stop it, verify the port is closed. No console needed: result goes to a file + exit code.
/// Usage: llama-swap-tray.exe --smoke-test [port]
/// </summary>
internal static class SmokeTest
{
    public static int Run(string baseDir, string[] args)
    {
        var lines = new List<string> { "smoke test " + DateTime.Now.ToString("O") };
        int port = Config.SmokeTestPort;
        if (args.Length >= 2)
        {
            if (!int.TryParse(args[1], out int p) || p is not (> 0 and < 65536))
            {
                Finish(baseDir, lines, "FAIL: invalid port argument '" + args[1] + "'");
                return 2;
            }
            port = p;
        }

        string exe = Path.Combine(baseDir, Config.ServerExe);
        var sink = new LogSink(Path.Combine(baseDir, Config.LogFile));
        var settings = AppSettings.Load(baseDir, sink);
        var missing = new List<string>();
        if (!File.Exists(exe)) missing.Add(exe);
        if (!File.Exists(settings.ConfigPath)) missing.Add(settings.ConfigPath);
        if (missing.Count > 0)
        {
            Finish(baseDir, lines, "FAIL: missing files: " + string.Join(", ", missing));
            return 2;
        }

        string listen = "127.0.0.1:" + port;
        if (Net.PortListening(listen))
        {
            Finish(baseDir, lines, "FAIL: port " + port + " already in use");
            return 3;
        }

        var server = new ServerController(baseDir, sink);
        server.Start(settings.ServerArgsFor(listen));
        lines.Add("started pid=" + server.Pid + " state=" + server.State);

        bool listening = false;
        var deadline = DateTime.Now.AddSeconds(30);
        while (DateTime.Now < deadline)
        {
            server.DetectUnexpectedExit();
            server.MarkRunning(listen);
            if (server.State == ServerState.Running)
            {
                listening = true;
                break;
            }
            Thread.Sleep(250);
        }

        if (!listening)
        {
            lines.Add("FAIL: server did not listen on " + listen + " within 30s; state=" + server.State);
            lines.AddRange(Tail(Path.Combine(baseDir, Config.LogFile), 30));
            server.Stop();
            sink.Dispose();
            Finish(baseDir, lines, "FAIL");
            return 1;
        }

        lines.Add("listening on " + listen + "; settling 5s");
        Thread.Sleep(5000);
        server.Stop();
        bool closed = WaitPortClosed(listen, 15000);
        lines.Add(closed ? "port closed after stop" : "port still open after stop");
        sink.Dispose();
        Finish(baseDir, lines, closed ? "PASS" : "FAIL");
        return closed ? 0 : 1;
    }

    private static List<string> Tail(string path, int count)
    {
        var all = new List<string>();
        try
        {
            all = File.ReadLines(path).ToList();
        }
        catch (IOException)
        {
        }
        return all.TakeLast(count).ToList();
    }

    private static bool WaitPortClosed(string listen, int ms)
    {
        var deadline = DateTime.Now.AddMilliseconds(ms);
        while (DateTime.Now < deadline)
        {
            if (!Net.PortListening(listen))
            {
                return true;
            }
            Thread.Sleep(250);
        }
        return !Net.PortListening(listen);
    }

    private static void Finish(string baseDir, List<string> lines, string verdict)
    {
        lines.Add("SMOKE TEST " + verdict);
        try
        {
            File.WriteAllLines(Path.Combine(baseDir, Config.SmokeResultFile), lines);
        }
        catch (IOException)
        {
        }
    }
}
