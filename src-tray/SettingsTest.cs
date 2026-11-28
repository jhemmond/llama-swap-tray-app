using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace LlamaSwapTray;

/// <summary>
/// Layout/visual check for the Settings window (the tray app's only window).
/// Opens the real form with the dark theme forced (like --menu-test forces the dark menu),
/// verifies the layout invariants (yaml editor fills its tab; Save/Reload and Cancel/Apply rows
/// are top-aligned; Server tab fields stay compact; Log tab viewer fills its tab and live-tails
/// a seeded log file; dark palette rendered) and captures a PNG per tab
    /// plus pixel probes.
/// Usage: llama-swap-tray.exe --settings-test
/// Exit codes: 0 = pass, 1 = layout check failed, 2 = window off screen,
/// 3 = visual probe mismatch (another window covers the settings window — close/minimize
/// other windows and re-run; the PNG shows what was on top).
/// </summary>
internal static class SettingsTest
{
    public static int Run(string baseDir)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        string tmpLog = Path.Combine(Path.GetTempPath(), "llama-swap-settings-test.log");
        using var log = new LogSink(tmpLog);
        var settings = AppSettings.Load(baseDir, log);
        // The Log tab tails this file (not the real llama-swap.log): one seeded line, plus one
        // line appended while the form is open (live-tail check).
        string viewLogPath = Path.Combine(Path.GetTempPath(), "llama-swap-settings-test-view.log");
        try { File.Delete(viewLogPath); } catch (IOException) { }
        using var viewLog = new LogSink(viewLogPath);
        viewLog.WriteLine("settings-test seed line");
        using var form = new SettingsForm(baseDir, settings, log, forceDark: true, logPath: viewLogPath)
        {
            TopMost = true, // keep user windows below the capture
        };
        form.Show();
        Pump(20);

        // Park the window in a known, fully visible spot (top-left of the working area) so the
        // capture is never clipped by a screen edge or the taskbar.
        Screen screen = Screen.PrimaryScreen
            ?? throw new InvalidOperationException("no primary screen");
        Rectangle wa = screen.WorkingArea;
        form.Location = new Point(wa.Left + 24, wa.Top + 24);
        form.BringToFront();
        form.Activate();
        Pump(10);

        var diag = new List<string>
        {
            "screen.WorkingArea=" + wa,
            "form.fitsWorkingArea=" + (wa.Width >= 24 + form.Width && wa.Height >= 24 + form.Height),
            "form.TopMost=" + form.TopMost,
            "form.Bounds=" + form.Bounds,
            "form.ClientSize=" + form.ClientSize,
            "form.BackColor=" + form.BackColor,
            "yamlLabel.BoundsInForm=" + form.BoundsInForm(form.YamlLabelControl),
            "yamlHost.BoundsInForm=" + form.YamlBoxHostBounds,
            "yamlBox.BoundsInForm=" + form.YamlBoxBounds,
            "save.BoundsInForm=" + form.BoundsInForm(form.SaveButtonControl),
            "reload.BoundsInForm=" + form.BoundsInForm(form.ReloadButtonControl),
            "cancel.BoundsInForm=" + form.BoundsInForm(form.CancelButtonControl),
            "apply.BoundsInForm=" + form.BoundsInForm(form.ApplyButtonControl),
        };

        // Hard layout invariants (these are what fail the build, exit 1).
        bool layoutPass = true;
        layoutPass &= Check("Save/Reload tops aligned", form.SaveButtonBounds.Top == form.ReloadButtonBounds.Top, diag);
        layoutPass &= Check("Cancel/Apply tops aligned", form.CancelButtonBounds.Top == form.ApplyButtonBounds.Top, diag);
        layoutPass &= Check("Cancel/Apply heights equal", form.CancelButtonBounds.Height == form.ApplyButtonBounds.Height, diag);
        layoutPass &= Check("yaml box fills its tab (tall)", form.YamlBoxBounds.Height >= 200, diag);
        layoutPass &= Check("yaml box fills its tab (wide)", form.YamlBoxBounds.Width >= 300, diag);
        layoutPass &= Check("yaml box fills its host frame", form.YamlBoxHostBounds.Height - form.YamlBoxBounds.Height <= 8, diag);
        layoutPass &= Check("dark form background", form.BackColor == FormTheme.Background, diag);

        // Pixel probes sample solid, glyph-free spots (button corners, host frame ring) so text
        // can't skew the sample. A mismatch means something else is on top of the window.
        Point tabPt = form.TabYamlCenterScreen();
        Color tabPixel = SamplePixel(new Point(tabPt.X + 24, tabPt.Y - 8));
        Color ringPixel = SamplePixel(form.PointToScreen(new Point(form.YamlBoxHostBounds.Left, form.YamlBoxHostBounds.Top + 40)));
        Point cancelPt = form.CancelCenterScreen();
        Color cancelPixel = SamplePixel(new Point(cancelPt.X + 24, cancelPt.Y - 8));
        Color bg1 = SamplePixel(form.PointToScreen(new Point(4, 535)));
        Color bg2 = SamplePixel(form.PointToScreen(new Point(400, 30)));
        diag.Add("px(selected tab, right corner)=" + tabPixel + " expected " + FormTheme.Hover);
        diag.Add("px(yaml host ring)=" + ringPixel + " expected " + FormTheme.Border);
        diag.Add("px(cancel button, right corner)=" + cancelPixel + " expected " + FormTheme.ButtonColor);
        diag.Add("px(form background a)=" + bg1 + " expected " + FormTheme.Background);
        diag.Add("px(form background b)=" + bg2 + " expected " + FormTheme.Background);
        bool probesPass = Check("selected tab painted with menu hover color", tabPixel == FormTheme.Hover, diag)
            & Check("yaml host ring painted with border color", ringPixel == FormTheme.Border, diag)
            & Check("cancel button painted with button color", cancelPixel == FormTheme.ButtonColor, diag)
            & Check("form background a", bg1 == FormTheme.Background, diag)
            & Check("form background b", bg2 == FormTheme.Background, diag);

        // Long path: the "Editing:" label must list the entire path (wrapped inside the form),
        // never cut off with "...". Goes through the real chain: config box -> UpdateYamlPathLabel.
        string origConfig = form.ConfigBoxControl.Text;
        string longPath = "C:\\very\\long\\path\\to\\some\\deeply\\nested\\folder\\structure\\on\\this\\machine\\config-llamacpp.yaml";
        form.ConfigBoxControl.Text = longPath;
        Pump(10);
        Rectangle pathLabel = form.BoundsInForm(form.YamlLabelControl);
        diag.Add("yamlLabel(long path).BoundsInForm=" + pathLabel);
        // The whole text must fit in the label's bounds (wrapped at the label's width);
        // otherwise the path is cut off.
        int needed = TextRenderer.MeasureText("Editing: " + longPath, form.YamlLabelControl.Font,
            new Size(Math.Max(pathLabel.Width, 1), 0), TextFormatFlags.WordBreak).Height;
        layoutPass &= Check("yaml: full path visible (wrapped text fits the label, no cut-off)",
            needed <= pathLabel.Height && pathLabel.Width <= form.ClientSize.Width - 24, diag);
        form.ConfigBoxControl.Text = origConfig;
        Pump(5);

        Rectangle capRect = Rectangle.Intersect(form.Bounds, wa);
        if (capRect.Width < 100 || capRect.Height < 100)
        {
            form.Close();
            return 2; // window off screen; nothing to capture
        }
        // Re-assert TopMost immediately before the pixel probes: a focus change during the
        // layout phase can drop the flag, and a plain window then paints over the samples.
        form.TopMost = true;
        Pump(5);
        var bmp = new Bitmap(capRect.Width, capRect.Height);
        using (var g = Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(capRect.Location, Point.Empty, capRect.Size);
        }

        // Server tab (first tab): the fields must stay compact (no blank box below the config
        // field), the note is the repo line, the required labels carry "*", and the "Apply
        // Config Live:" checkbox lives on the editor tab.
        layoutPass &= Check("editor: 'Apply Config Live:' checkbox present", form.ApplyLiveLabel == "Apply Config Live:", diag);
        form.SelectTab(0);
        Pump(10);
        Rectangle cfg = form.ConfigBoxHostBounds;
        Rectangle note = form.ServerNoteBounds;
        diag.Add("cfgHost.BoundsInForm=" + cfg);
        diag.Add("serverNote.BoundsInForm=" + note);
        layoutPass &= Check("server: config field compact (no blank box below it)", cfg.Height <= 36, diag);
        layoutPass &= Check("server: note sits right under the config field", note.Top >= cfg.Bottom && note.Top - cfg.Bottom <= 24, diag);
        layoutPass &= Check("server: note points at the repository", form.ServerNoteText == "Please refer to llama-swap repository on Github for proper configuration.", diag);
        layoutPass &= Check("server: required labels marked *", form.ServerRequiredLabelsMarked(), diag);
        var bmp2 = new Bitmap(capRect.Width, capRect.Height);
        using (var g2 = Graphics.FromImage(bmp2))
        {
            g2.CopyFromScreen(capRect.Location, Point.Empty, capRect.Size);
        }

        // Log tab (third tab): the viewer fills the tab, shows the seeded line, and picks up a
        // line appended while the form is open (live tail).
        form.SelectTab(2);
        Pump(10);
        diag.Add("logBox.BoundsInForm=" + form.LogBoxBounds);
        layoutPass &= Check("log box fills its tab (tall)", form.LogBoxBounds.Height >= 200, diag);
        layoutPass &= Check("log box fills its tab (wide)", form.LogBoxBounds.Width >= 300, diag);
        layoutPass &= Check("log box fills its host frame", form.LogBoxHostBounds.Height - form.LogBoxBounds.Height <= 8, diag);
        layoutPass &= Check("log: shows existing log content", form.LogBoxControl.Text.Contains("settings-test seed line"), diag);
        viewLog.WriteLine("settings-test live line");
        bool sawLive = false;
        for (int i = 0; i < 60 && !sawLive; i++)
        {
            Pump(1);
            sawLive = form.LogBoxControl.Text.Contains("settings-test live line");
        }
        layoutPass &= Check("log: live tail picks up new lines", sawLive, diag);
        var bmp3 = new Bitmap(capRect.Width, capRect.Height);
        using (var g3 = Graphics.FromImage(bmp3))
        {
            g3.CopyFromScreen(capRect.Location, Point.Empty, capRect.Size);
        }
        form.Close();
        string png = Path.Combine(baseDir, "settings-theme-test.png");
        string pngServer = Path.Combine(baseDir, "settings-server-test.png");
        string pngLog = Path.Combine(baseDir, "settings-log-test.png");
        try
        {
            bmp.Save(png, ImageFormat.Png);
            bmp2.Save(pngServer, ImageFormat.Png);
            bmp3.Save(pngLog, ImageFormat.Png);
        }
        catch (Exception ex)
        {
            diag.Add("PNG save failed: " + ex.Message);
        }
        finally
        {
            bmp.Dispose();
            bmp2.Dispose();
            bmp3.Dispose();
        }

        if (!probesPass)
        {
            diag.Add("OCCLUDED: another window covers the settings window; close/minimize it and re-run.");
        }
        File.WriteAllLines(Path.Combine(baseDir, "settings-test-diag.txt"), diag);
        if (!layoutPass)
        {
            return 1;
        }
        return probesPass ? 0 : 3;
    }

    private static bool Check(string what, bool ok, List<string> diag)
    {
        diag.Add((ok ? "PASS: " : "FAIL: ") + what);
        return ok;
    }

    private static Color SamplePixel(Point p)
    {
        using var b = new Bitmap(1, 1);
        using var g = Graphics.FromImage(b);
        g.CopyFromScreen(p, Point.Empty, new Size(1, 1));
        return b.GetPixel(0, 0);
    }

    private static void Pump(int n)
    {
        for (int i = 0; i < n; i++)
        {
            Application.DoEvents();
            Thread.Sleep(50);
        }
    }
}
