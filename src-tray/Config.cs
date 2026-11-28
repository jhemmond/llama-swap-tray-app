namespace LlamaSwapTray;

/// <summary>
/// All user-facing constants in one place. Runtime server settings (listen host/port,
/// --watch-config, config file path) live in AppSettings, loaded from llama-swap-tray.json.
/// </summary>
internal static class Config
{
    public const string MutexName = "Local\\llama-swap-tray-single-instance";
    public const string ServerExe = "llama-swap.exe";
    public const string YamlFile = "config-llamacpp.yaml";
    public const string AppSettingsFile = "llama-swap-tray.json";
    public const string UiHost = "<your-lan-ip>";
    public const string LogFile = "llama-swap.log";
    public const string RotatedLogFile = "llama-swap.log.1";
    public const int MaxLogLines = 1000;
    public const int MaxLogAgeDays = 7;
    public const string SmokeResultFile = "smoke-test-result.txt";
    public const int SmokeTestPort = 9998;
}
