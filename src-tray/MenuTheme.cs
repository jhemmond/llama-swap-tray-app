using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LlamaSwapTray;

/// <summary>
/// Tray menu theming that follows the Windows app theme: when the system is in dark mode
/// (AppsUseLightTheme = 0) and not in high contrast, an all-dark, Docker-style menu (dark
/// background, light-gray hover with dark text, dark separators, no light border) is drawn
/// by a custom renderer. Otherwise the default light rendering is left untouched. .NET 8 has
/// no built-in ToolStrip dark mode, hence the explicit theming.
/// </summary>
internal static class MenuTheme
{
    public static readonly Color Background = Color.FromArgb(0x1E, 0x1E, 0x1E);
    public static readonly Color Hover = Color.FromArgb(0xC8, 0xC8, 0xC8);
    public static readonly Color Text = Color.White;
    public static readonly Color TextOnHover = Color.FromArgb(0x1E, 0x1E, 0x1E);
    public static readonly Color DisabledText = Color.FromArgb(0x8A, 0x8A, 0x8A);
    public static readonly Color Separator = Color.FromArgb(0x45, 0x45, 0x45);
    public static readonly Color Border = Background;
    public static readonly Color IconColor = Color.FromArgb(0x9E, 0x9E, 0x9E);

    private const string ThemeSubKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string ThemeValueName = "AppsUseLightTheme";

    /// <summary>True when the dark theme is active: system dark mode and not high contrast.</summary>
    public static bool IsDark => !SystemInformation.HighContrast && IsSystemDarkMode();

    /// <summary>Applies the dark menu when the system is in dark mode; leaves the default light rendering otherwise.</summary>
    public static void Apply(ContextMenuStrip menu)
    {
        if (!IsDark)
        {
            return; // light system theme (or high contrast): keep the default light rendering
        }
        ApplyDark(menu);
    }

    /// <summary>Unconditionally applies the dark menu (used by --menu-test).</summary>
    internal static void ApplyDark(ContextMenuStrip menu)
    {
        menu.Renderer = new DarkMenuRenderer();
        menu.GripStyle = ToolStripGripStyle.Hidden;
        menu.BackColor = Background;
    }

    private static bool IsSystemDarkMode()
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(ThemeSubKey);
        return key?.GetValue(ThemeValueName) is int lightTheme && lightTheme == 0;
    }

    private sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new ProfessionalColorTable())
        {
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using var brush = new SolidBrush(Background);
            e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var pen = new Pen(Border);
            Rectangle b = e.AffectedBounds;
            e.Graphics.DrawRectangle(pen, b.X, b.Y, b.Width - 1, b.Height - 1);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
        {
            // The professional renderer paints a light gradient stripe in the menu's image-margin
            // column (strip-level, before the items). Paint it with the background color so the
            // left edge stays dark (no white left bar); hovered rows cover it from above.
            using var brush = new SolidBrush(Background);
            e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (e.Item.Selected || e.Item.Pressed)
            {
                // Items are painted on an offscreen bitmap where the item sits at (0,0), so the
                // highlight must be filled in item-local coordinates (covers the full row width,
                // including the image-margin column).
                using var brush = new SolidBrush(Hover);
                e.Graphics.FillRectangle(brush, new Rectangle(Point.Empty, e.Item.Size));
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            string? text = e.Text;
            Font? font = e.TextFont;
            if (string.IsNullOrEmpty(text) || font is null)
            {
                return;
            }
            bool hovered = e.Item.Selected || e.Item.Pressed;
            Color color = !e.Item.Enabled ? DisabledText : hovered ? TextOnHover : Text;
            TextRenderer.DrawText(e.Graphics, text, font, e.TextRectangle, color, e.TextFormat);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using var pen = new Pen(Separator);
            int y = e.Item.Bounds.Top + e.Item.Bounds.Height / 2;
            e.Graphics.DrawLine(pen, e.Item.Bounds.Left, y, e.Item.Bounds.Right, y);
        }

        protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e)
        {
            Image? image = e.Image;
            if (image is null)
            {
                return;
            }
            // The glyphs are flat single-color shapes, so re-tinting the opaque pixels keeps them
            // legible per row state (gray on dark, dark on the hover row, dimmed when disabled).
            Color color = !e.Item.Enabled
                ? DisabledText
                : e.Item.Selected || e.Item.Pressed ? TextOnHover : IconColor;
            using var tinted = Tint((Bitmap)image, color);
            e.Graphics.DrawImage(tinted, e.ImageRectangle);
        }

        private static Bitmap Tint(Bitmap source, Color color)
        {
            var result = new Bitmap(source.Width, source.Height);
            for (int x = 0; x < source.Width; x++)
            {
                for (int y = 0; y < source.Height; y++)
                {
                    Color px = source.GetPixel(x, y);
                    if (px.A > 0)
                    {
                        result.SetPixel(x, y, Color.FromArgb(px.A, color.R, color.G, color.B));
                    }
                }
            }
            return result;
        }
    }
}
