using System.Drawing;
using System.Windows.Forms;

namespace LlamaSwapTray;

/// <summary>
/// Invisible, non-activating top-level window so the app receives WM_QUERYENDSESSION
/// (logoff/shutdown) and can stop the server cleanly.
/// </summary>
internal sealed class ShutdownForm : Form
{
    public event Action? SessionEnding;

    /// <summary>Runs an action on the UI thread.</summary>
    public void BeginUi(Action action) => BeginInvoke(action);

    public ShutdownForm()
    {
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Location = new Point(0, 0);
        Size = new Size(1, 1);
        Opacity = 0f;
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x00000080 | 0x08000000; // WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE
            return cp;
        }
    }

    protected override void WndProc(ref Message message)
    {
        base.WndProc(ref message);
        if (message.Msg == 0x0011) // WM_QUERYENDSESSION
        {
            SessionEnding?.Invoke();
        }
    }
}
