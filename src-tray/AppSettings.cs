using System.IO;
using System.Net;
using System.Text.Json;

namespace LlamaSwapTray;

/// <summary>
/// User-configurable server start settings, persisted in llama-swap-tray.json next to the
/// tray exe. Loaded once at startup; edited only from the Settings window (UI thread).
/// </summary>
internal sealed class AppSettings
{
    public string ListenHost { get; set; } = "0.0.0.0";
    public int ListenPort { get; set; } = 9999;
    public bool WatchConfig { get; set; } = true;
    public string ConfigPath { get; set; } = "";

    public string ListenAddress => ListenHost + ":" + ListenPort;

    /// <summary>Full command line for the server process.</summary>
    public string ServerArgs => ServerArgsFor(ListenAddress);

    /// <summary>Command line with a forced listen address (used by the smoke test).</summary>
    public string ServerArgsFor(string listenAddress)
    {
        string args = "-listen " + listenAddress;
        if (WatchConfig)
        {
            args += " --watch-config";
        }
        args += " -config \"" + ConfigPath + "\"";
        return args;
    }

    public string PauseUrl => "http://" + UrlHost + ":" + ListenPort + "/api/models/pause";
    public string ResumeUrl => "http://" + UrlHost + ":" + ListenPort + "/api/models/resume";
    public string EventsUrl => "http://" + UrlHost + ":" + ListenPort + "/api/events";
    public string UiUrl => "http://" + UiUrlHost + ":" + ListenPort + "/ui/#/models";

    private string UrlHost => ListenHost is "0.0.0.0" or "*" ? "127.0.0.1" : ListenHost;

    /// <summary>
    /// Host for the web UI: the listen host when it is specific, otherwise the machine's
    /// LAN IP (127.0.0.1 if there is no up LAN adapter).
    /// </summary>
    private string UiUrlHost =>
        ListenHost is "0.0.0.0" or "*" ? Net.GetLanIpv4() ?? "127.0.0.1" : ListenHost;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private sealed record FileFormat(string ListenHost, int ListenPort, bool WatchConfig, string ConfigPath);

    /// <summary>
    /// Loads settings from llama-swap-tray.json. Missing file: defaults (first run).
    /// Unreadable/corrupt file or invalid values: logged + defaults.
    /// </summary>
    public static AppSettings Load(string baseDir, LogSink log)
    {
        string path = Path.Combine(baseDir, Config.AppSettingsFile);
        AppSettings defaults = Defaults(baseDir);
        if (!File.Exists(path))
        {
            log.WriteLine("tray: no " + Config.AppSettingsFile + "; using defaults");
            return defaults;
        }
        try
        {
            FileFormat f =
                JsonSerializer.Deserialize<FileFormat>(File.ReadAllText(path), JsonOpts)
                ?? throw new Exception("empty settings file");
            var s = new AppSettings
            {
                ListenHost = f.ListenHost,
                ListenPort = f.ListenPort,
                WatchConfig = f.WatchConfig,
                ConfigPath = f.ConfigPath,
            };
            s.Normalize(path, log);
            return s;
        }
        catch (Exception ex)
        {
            log.WriteLine("tray: failed to read " + path + " (" + ex.Message + "); using defaults");
            return defaults;
        }
    }

    public void Save(string baseDir)
    {
        string path = Path.Combine(baseDir, Config.AppSettingsFile);
        FileFormat payload = new(ListenHost, ListenPort, WatchConfig, ConfigPath);
        File.WriteAllText(path, JsonSerializer.Serialize(payload, JsonOpts) + Environment.NewLine);
    }

    /// <summary>Replaces invalid values with defaults and logs what was fixed.</summary>
    private void Normalize(string path, LogSink log)
    {
        string problems = "";
        if (string.IsNullOrWhiteSpace(ListenHost) || !IPAddress.TryParse(ListenHost, out _))
        {
            problems += "listenHost='" + ListenHost + "'";
            ListenHost = "0.0.0.0";
        }
        if (ListenPort is < 1 or > 65535)
        {
            if (problems.Length > 0) problems += ", ";
            problems += "listenPort=" + ListenPort;
            ListenPort = 9999;
        }
        if (string.IsNullOrWhiteSpace(ConfigPath))
        {
            if (problems.Length > 0) problems += ", ";
            problems += "configPath empty";
            ConfigPath = Path.Combine(Path.GetDirectoryName(path)!, Config.YamlFile);
        }
        else if (!Path.IsPathRooted(ConfigPath))
        {
            if (problems.Length > 0) problems += ", ";
            problems += "configPath relative";
            ConfigPath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, ConfigPath));
        }
        if (problems.Length > 0)
        {
            log.WriteLine("tray: " + path + " had invalid values (" + problems + "); replaced with defaults");
        }
    }

    public static AppSettings Defaults(string baseDir) => new()
    {
        ListenHost = "0.0.0.0",
        ListenPort = 9999,
        WatchConfig = true,
        ConfigPath = Path.Combine(baseDir, Config.YamlFile),
    };
}
