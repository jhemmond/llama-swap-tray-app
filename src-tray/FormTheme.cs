using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LlamaSwapTray;

/// <summary>
/// Dark theme for the Settings window, using the same palette as the tray menu (MenuTheme).
/// Applied when MenuTheme.IsDark is true (the window always matches the right-click menu);
/// --settings-test forces it on for the visual check.
/// </summary>
internal static class FormTheme
{
    public static readonly Color Background = MenuTheme.Background; // #1E1E1E
    public static readonly Color Text = MenuTheme.Text;             // white
    public static readonly Color Muted = MenuTheme.DisabledText;    // #8A8A8A
    public static readonly Color Error = Color.Firebrick;
    public static readonly Color Accent = Color.FromArgb(0xD1, 0x34, 0x38); // required-field "*", unsaved-changes flag
    public static readonly Color Border = MenuTheme.Separator;      // #454545
    public static readonly Color Hover = MenuTheme.Hover;           // #C8C8C8
    public static readonly Color TextOnHover = MenuTheme.TextOnHover;
    public static readonly Color ButtonColor = Color.FromArgb(0x2D, 0x2D, 0x2D);

    /// <summary>True when the dark theme is active (same condition the tray menu follows).</summary>
    public static bool IsActive => MenuTheme.IsDark;

    /// <summary>Sets the dark palette on a control tree. Buttons are skipped (use StyleButton).</summary>
    public static void Apply(Control root)
    {
        if (root is not Button)
        {
            root.BackColor = Background;
            root.ForeColor = Text;
        }
        foreach (Control child in root.Controls)
        {
            Apply(child);
        }
    }

    /// <summary>Flat dark button; hover uses the menu's hover color with dark text.</summary>
    public static void StyleButton(Button b)
    {
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.BorderColor = Border;
        b.FlatAppearance.MouseOverBackColor = Hover;
        b.FlatAppearance.MouseDownBackColor = Hover;
        b.BackColor = ButtonColor;
        b.ForeColor = Text;
        b.MouseEnter += (_, _) =>
        {
            b.BackColor = Hover;
            b.ForeColor = TextOnHover;
            b.FlatAppearance.BorderColor = Hover;
        };
        b.MouseLeave += (_, _) =>
        {
            b.BackColor = ButtonColor;
            b.ForeColor = Text;
            b.FlatAppearance.BorderColor = Border;
        };
    }

    /// <summary>Dark title bar (DWMWA_USE_IMMERSIVE_DARK_MODE) for a dark-themed form.</summary>
    public static void SetDarkTitleBar(Form form)
    {
        int enabled = 1;
        _ = DwmSetWindowAttribute(form.Handle, 20, ref enabled, sizeof(int));
    }

    [DllImport("dwmapi.dll", SetLastError = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
