using System.Threading;
using System.Windows.Forms;

namespace LlamaSwapTray;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length >= 1 && string.Equals(args[0], "--menu-test", StringComparison.OrdinalIgnoreCase))
        {
            Environment.Exit(MenuTest.Run(AppContext.BaseDirectory));
        }
        if (args.Length >= 1 && string.Equals(args[0], "--smoke-test", StringComparison.OrdinalIgnoreCase))
        {
            Environment.Exit(SmokeTest.Run(AppContext.BaseDirectory, args));
        }
        if (args.Length >= 1 && string.Equals(args[0], "--settings-test", StringComparison.OrdinalIgnoreCase))
        {
            Environment.Exit(SettingsTest.Run(AppContext.BaseDirectory));
        }

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        using var mutex = new Mutex(true, Config.MutexName, out bool createdNew);
        if (!createdNew)
        {
            Application.Run(new RunningNotice());
            return;
        }
        Application.Run(new TrayApp(AppContext.BaseDirectory));
    }

    /// <summary>Shown when a second copy is launched: brief balloon, no second server.</summary>
    private sealed class RunningNotice : ApplicationContext
    {
        public RunningNotice()
        {
            var tray = new NotifyIcon
            {
                Icon = TrayIcons.Create(TrayIcons.TransitionColor),
                Text = "Already running",
                Visible = true,
            };
            tray.ShowBalloonTip(4000, "llama-swap-tray", "Already running — see the system tray.", ToolTipIcon.Info);
            var timer = new System.Windows.Forms.Timer { Interval = 5000 };
            timer.Tick += (_, _) =>
            {
                tray.Visible = false;
                Application.Exit();
            };
            timer.Start();
        }
    }
}
