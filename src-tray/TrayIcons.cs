using System.Drawing;
using System.Drawing.Drawing2D;

namespace LlamaSwapTray;

/// <summary>Draws the tray icons at runtime (status dot on a dark rounded square) — no asset files.</summary>
internal static class TrayIcons
{
    public static readonly Color RunningColor = Color.FromArgb(0x22, 0xC5, 0x5E);
    public static readonly Color PausedColor = Color.FromArgb(0xFA, 0xCC, 0x15);
    public static readonly Color TransitionColor = Color.FromArgb(0xEA, 0xB3, 0x08);
    public static readonly Color StoppedColor = Color.FromArgb(0xEF, 0x44, 0x44);

    public static Icon Create(Color status)
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using var bg = new SolidBrush(Color.FromArgb(0x1E, 0x22, 0x2A));
            using (var path = RoundedRect(1, 1, 30, 30, 8))
            {
                g.FillPath(bg, path);
            }
            using var dot = new SolidBrush(status);
            g.FillEllipse(dot, 10, 10, 12, 12);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }

    private static GraphicsPath RoundedRect(int x, int y, int w, int h, int radius)
    {
        var path = new GraphicsPath();
        int d = radius * 2;
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
