using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace LlamaSwapTray;

/// <summary>
/// Headless visual check: builds the tray menu (same theme and items as TrayApp), shows it
/// briefly at the left screen edge, captures a PNG, and exits.
/// Usage: llama-swap-tray.exe --menu-test
/// </summary>
internal static class MenuTest
{
    public static int Run(string baseDir)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        Color icon = MenuTheme.IconColor;
        var menu = new ContextMenuStrip();
        void Add(string text, Bitmap image) => menu.Items.Add(new ToolStripMenuItem(text) { Image = image });
        Add("Open UI", MenuIcons.OpenUi(icon));
        Add("Stop server", MenuIcons.Stop(icon));
        Add("Pause server", MenuIcons.Pause(icon));
        Add("Restart", MenuIcons.Restart(icon));
        Add("Settings…", MenuIcons.Settings(icon));
        Add("Exit", MenuIcons.Exit(icon));
        MenuTheme.ApplyDark(menu);

        var anchor = new Form
        {
            ShowInTaskbar = false,
            FormBorderStyle = FormBorderStyle.None,
            StartPosition = FormStartPosition.Manual,
            Location = new Point(0, 400),
            Size = new Size(1, 1),
            Opacity = 0f,
        };
        anchor.Show();
        menu.Show(anchor, new Point(0, 0));
        for (int i = 0; i < 8; i++)
        {
            Application.DoEvents();
            Thread.Sleep(50);
        }
        // Simulate hover on the second item so the hover rendering is verified by pixel probes too.
        // .NET 8: hover state is the item's Selected flag, set through the public Select() API
        // (the same path the framework takes on mouse-enter hot tracking).
        var hoverItem = menu.Items[1];
        hoverItem.Select();
        hoverItem.Invalidate();
        for (int i = 0; i < 8; i++)
        {
            Application.DoEvents();
            Thread.Sleep(50);
        }
        Screen screen = Screen.PrimaryScreen
            ?? throw new InvalidOperationException("no primary screen");
        Point origin = anchor.PointToScreen(Point.Empty);
        var diag = new List<string>
        {
            "menu.Location=" + menu.Location,
            "menu.Bounds=" + menu.Bounds,
            "menu.Size=" + menu.Size,
            "menu.Visible=" + menu.Visible,
            "anchorOrigin=" + origin,
            "screen=" + screen.Bounds,
        };
        var probes = new List<Point>();
        foreach (int x in new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 12, 14, 16, 18, 20, 24, 28, 30, 32, 34, 40, 60, 100, 130, 139 })
        {
            probes.Add(new Point(origin.X + x, origin.Y + 5));
        }
        foreach (int y in new[] { 400, 401, 402, 405, 410, 430, 460, 500, 510, 513 })
        {
            probes.Add(new Point(origin.X + 7, origin.Y + (y - 400)));
        }
        // Hover row (item 1, y 423..445) sweep: expect the hover color across the row and dark text in the text area.
        foreach (int x in new[] { 0, 4, 8, 12, 16, 20, 28, 40, 60, 80, 100, 120, 135, 139 })
        {
            probes.Add(new Point(origin.X + x, origin.Y + 33));
            probes.Add(new Point(origin.X + x, origin.Y + 41));
        }
        probes.Add(new Point(origin.X + 7, origin.Y - 5));
        foreach (Point p in probes)
        {
            diag.Add("px(" + p.X + "," + p.Y + ")=" + SamplePixel(p));
        }
        File.WriteAllLines(Path.Combine(baseDir, "menu-test-diag.txt"), diag);
        Rectangle capRect = Rectangle.Intersect(
            new Rectangle(origin.X - 8, origin.Y - 8, Math.Max(320, menu.Width) + 16, Math.Max(220, menu.Height) + 16),
            screen.Bounds);
        if (capRect.Width < 10 || capRect.Height < 10)
        {
            menu.Hide();
            anchor.Close();
            return 2; // anchor point off screen; nothing to capture
        }

        var bmp = new Bitmap(capRect.Width, capRect.Height);
        using (var g = Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(capRect.Location, Point.Empty, capRect.Size);
        }
        menu.Hide();
        anchor.Close();
        bmp.Save(Path.Combine(baseDir, "menu-theme-test.png"), ImageFormat.Png);
        bmp.Dispose();
        return 0;
    }

    private static Color SamplePixel(Point p)
    {
        using var b = new Bitmap(1, 1);
        using var g = Graphics.FromImage(b);
        g.CopyFromScreen(p, Point.Empty, new Size(1, 1));
        return b.GetPixel(0, 0);
    }
}
