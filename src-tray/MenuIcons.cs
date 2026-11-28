using System.Drawing;
using System.Drawing.Drawing2D;

namespace LlamaSwapTray;

/// <summary>
/// Draws the 16x16 tray menu item glyphs at runtime (same no-asset approach as TrayIcons).
/// In the dark menu the glyphs are re-tinted per row state by MenuTheme's renderer, so the
/// source color only matters for the default light menu.
/// </summary>
internal static class MenuIcons
{
    public const int Size = 16;

    /// <summary>Glyph color for the default light menu.</summary>
    public static readonly Color Light = Color.FromArgb(0x4A, 0x4A, 0x4A);

    /// <summary>Open UI — a monitor.</summary>
    public static Bitmap OpenUi(Color c) => Draw(g =>
    {
        using var pen = new Pen(c, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawRectangle(pen, 2, 2, 12, 9);
        g.DrawLine(pen, 8, 11, 8, 13);
        g.DrawLine(pen, 5, 14, 11, 14);
    });

    /// <summary>Start server / Resume server — a play triangle.</summary>
    public static Bitmap Play(Color c) => Draw(g =>
    {
        using var brush = new SolidBrush(c);
        g.FillPolygon(brush, new[] { new Point(4, 2), new Point(4, 14), new Point(14, 8) });
    });

    /// <summary>Stop server — a filled square.</summary>
    public static Bitmap Stop(Color c) => Draw(g =>
    {
        using var brush = new SolidBrush(c);
        g.FillRectangle(brush, 4, 4, 8, 8);
    });

    /// <summary>Pause server — two bars.</summary>
    public static Bitmap Pause(Color c) => Draw(g =>
    {
        using var brush = new SolidBrush(c);
        g.FillRectangle(brush, 3, 3, 3, 10);
        g.FillRectangle(brush, 10, 3, 3, 10);
    });

    /// <summary>Restart — a circular arrow (gap at the top, arrowhead in the direction of travel).</summary>
    public static Bitmap Restart(Color c) => Draw(g =>
    {
        using var pen = new Pen(c, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawArc(pen, 3, 3, 10, 10, 300, 300);
        double a = 240 * Math.PI / 180; // arc end
        float ex = (float)(8 + 5 * Math.Cos(a));
        float ey = (float)(8 + 5 * Math.Sin(a));
        float dx = (float)(-Math.Sin(a)); // direction of travel
        float dy = (float)(Math.Cos(a));
        using var brush = new SolidBrush(c);
        g.FillPolygon(brush, new[]
        {
            new Point((int)(ex + dx * 4f + 0.5f), (int)(ey + dy * 4f + 0.5f)),
            new Point((int)(ex + dy * 2.4f + 0.5f), (int)(ey - dx * 2.4f + 0.5f)),
            new Point((int)(ex - dy * 2.4f + 0.5f), (int)(ey + dx * 2.4f + 0.5f)),
        });
    });

    /// <summary>Settings — a gear (ring, hub dot, eight teeth).</summary>
    public static Bitmap Settings(Color c) => Draw(g =>
    {
        using var stub = new Pen(c, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        for (int i = 0; i < 8; i++)
        {
            double a = i * Math.PI / 4;
            g.DrawLine(stub,
                (float)(8 + 4.5 * Math.Cos(a)), (float)(8 + 4.5 * Math.Sin(a)),
                (float)(8 + 6.5 * Math.Cos(a)), (float)(8 + 6.5 * Math.Sin(a)));
        }
        using var pen = new Pen(c, 2f);
        g.DrawEllipse(pen, 3, 3, 10, 10);
        using var brush = new SolidBrush(c);
        g.FillEllipse(brush, 6.5f, 6.5f, 3, 3);
    });

    /// <summary>Exit — a power symbol (circle with a gap at the top, bar through the gap).</summary>
    public static Bitmap Exit(Color c) => Draw(g =>
    {
        using var pen = new Pen(c, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawArc(pen, 3, 3, 10, 10, 300, 300);
        g.DrawLine(pen, 8, 1, 8, 8);
    });

    private static Bitmap Draw(Action<Graphics> draw)
    {
        var bmp = new Bitmap(Size, Size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            draw(g);
        }
        return bmp;
    }
}
