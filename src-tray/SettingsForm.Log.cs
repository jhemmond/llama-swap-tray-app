using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace LlamaSwapTray;

/// <summary>
/// "Log" tab (third tab) of the settings window: live view of the combined tray + server log
/// (llama-swap.log next to the exe). Read-only; a 1 s timer tails the file by reading only the
/// newly appended bytes, and fully reloads when the file rotates (shrinks). A trailing line
/// without a newline (an in-progress or torn write) is held back until it is terminated, so a
/// partial line is never shown. "Follow latest:" keeps the view pinned to the bottom.
/// </summary>
internal sealed partial class SettingsForm
{
    private TextBox _logBox = null!;
    private Panel _logBoxHost = null!;
    private CheckBox _followBox = null!;
    private Label _logStatus = null!;
    private System.Windows.Forms.Timer _logTimer = null!;
    private string _logPath = "";
    private long _logSeenBytes = -1;
    private byte[] _logPending = Array.Empty<byte>();

    private Panel BuildLogTab()
    {
        _logBox = new TextBox
        {
            Multiline = true,
            WordWrap = false,
            ScrollBars = ScrollBars.Both,
            ReadOnly = true,
            MaxLength = 0, // the log can exceed the 32767-char default
            Font = new Font("Consolas", 9.5f),
        };
        _logBoxHost = WrapEditor(_logBox);
        _logBoxHost.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _followBox = new CheckBox
        {
            Text = "Follow latest:",
            AutoSize = true,
            Checked = true,
            Margin = new Padding(0),
        };
        _followBox.CheckedChanged += (_, _) =>
        {
            if (_followBox.Checked)
            {
                ScrollLogToEnd();
            }
        };
        _logStatus = new Label
        {
            AutoSize = false,
            AutoEllipsis = true,
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(12, 0, 0, 0),
        };
        _logTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _logTimer.Tick += (_, _) => PollLog();
        _logTimer.Start();
        FormClosed += (_, _) => _logTimer.Stop();

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Padding = new Padding(12),
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // viewer
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); // Follow / status
        layout.SetColumnSpan(_logBoxHost, 2);
        layout.Controls.Add(_logBoxHost, 0, 0);
        layout.Controls.Add(_followBox, 0, 1);
        layout.Controls.Add(_logStatus, 1, 1);

        var page = new Panel { Dock = DockStyle.Fill };
        page.Controls.Add(layout);
        PollLog();
        return page;
    }

    /// <summary>Tails the log file: reads only the newly appended bytes, full reload on rotation.</summary>
    private void PollLog()
    {
        try
        {
            if (!File.Exists(_logPath))
            {
                SetLogStatus("log file not found: " + _logPath, true);
                return;
            }
            using FileStream fs = new(_logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            long len = fs.Length;
            if (_logSeenBytes < 0 || len < _logSeenBytes)
            {
                // First read, or the file rotated/truncated: replace the view.
                _logBox.Clear();
                _logPending = ReadBytes(fs, 0, len);
                _logSeenBytes = len;
            }
            else if (len > _logSeenBytes)
            {
                _logPending = AppendBytes(_logPending, ReadBytes(fs, _logSeenBytes, len - _logSeenBytes));
                _logSeenBytes = len;
            }
            FlushPending();
        }
        catch (IOException)
        {
            SetLogStatus("could not read " + _logPath, true);
        }
    }

    /// <summary>Shows the newline-terminated part of _logPending and holds back the rest (a line still being written).</summary>
    private void FlushPending()
    {
        int lastNl = Array.LastIndexOf(_logPending, (byte)'\n');
        if (lastNl < 0)
        {
            return;
        }
        byte[] complete = _logPending[..(lastNl + 1)];
        _logPending = _logPending[(lastNl + 1)..];
        _logBox.AppendText(Encoding.UTF8.GetString(complete));
        if (_followBox.Checked)
        {
            ScrollLogToEnd();
        }
        SetLogStatus("", false);
    }

    private void ScrollLogToEnd()
    {
        if (!_logBox.IsHandleCreated)
        {
            return;
        }
        _logBox.Select(_logBox.Text.Length, 0);
        _logBox.ScrollToCaret();
    }

    private void SetLogStatus(string message, bool isError)
    {
        if (isError)
        {
            _logStatus.Text = message;
            _logStatus.ForeColor = FormTheme.Error;
        }
        else
        {
            _logStatus.Text = _logPath + "  (" + _logBox.Lines.Length + " lines)";
            _logStatus.ForeColor = _dark ? FormTheme.Muted : Color.FromArgb(0x44, 0x44, 0x44);
        }
    }

    private static byte[] ReadBytes(FileStream fs, long offset, long count)
    {
        byte[] buf = new byte[count];
        long got = 0;
        fs.Seek(offset, SeekOrigin.Begin);
        while (got < count)
        {
            int n = fs.Read(buf, (int)got, (int)(count - got));
            if (n <= 0)
            {
                return buf[..(int)got]; // the file shrank mid-read (rotated); the next poll reloads
            }
            got += n;
        }
        return buf;
    }

    private static byte[] AppendBytes(byte[] a, byte[] b)
    {
        if (b.Length == 0)
        {
            return a;
        }
        if (a.Length == 0)
        {
            return b;
        }
        byte[] r = new byte[a.Length + b.Length];
        Array.Copy(a, 0, r, 0, a.Length);
        Array.Copy(b, 0, r, a.Length, b.Length);
        return r;
    }

    /// <summary>Reference to the log viewer (layout/content check for --settings-test).</summary>
    internal TextBox LogBoxControl => _logBox;
    /// <summary>Bounds of the log viewer (layout check for --settings-test).</summary>
    internal Rectangle LogBoxBounds => BoundsInForm(_logBox);
    /// <summary>Bounds of the frame around the log viewer (layout check for --settings-test).</summary>
    internal Rectangle LogBoxHostBounds => BoundsInForm(_logBoxHost);
}
