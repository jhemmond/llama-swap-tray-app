using System.Globalization;
using System.Text;

namespace LlamaSwapTray;

/// <summary>
/// Append-only, timestamped log file capped at Config.MaxLogLines lines or Config.MaxLogAgeDays
/// days (whichever hits first). When a cap is hit the file is rotated to log.1, overwriting the
/// previous segment. A torn last line from a crash is terminated on open so entries stay on
/// their own lines. All failures are swallowed: logging must never take the server down.
/// </summary>
internal sealed class LogSink : IDisposable
{
    private const string TimestampFormat = "yyyy-MM-dd HH:mm:ss";
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(Config.MaxLogAgeDays);

    private readonly object _gate = new();
    private readonly string _path;
    private StreamWriter? _writer;
    private int _lineCount;
    private DateTime _firstLineAt = DateTime.Now;

    public LogSink(string path)
    {
        _path = path;
        _writer = Open();
    }

    public void WriteLine(string? line)
    {
        if (line is null)
        {
            return;
        }
        string text = "[" + DateTime.Now.ToString(TimestampFormat) + "] " + line;
        lock (_gate)
        {
            try
            {
                _writer ??= Open();
                if (_writer is null)
                {
                    return;
                }
                MaybeRotate();
                if (_writer is null)
                {
                    return;
                }
                _writer.WriteLine(text);
                _writer.Flush();
                _lineCount++;
            }
            catch (IOException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _writer?.Dispose();
            _writer = null;
        }
    }

    private StreamWriter? Open()
    {
        FileStream fs;
        try
        {
            fs = new FileStream(_path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
        try
        {
            if (TornLastLine())
            {
                fs.WriteByte((byte)'\n'); // terminate the torn line so new entries start on their own line
            }
            ScanExisting();
            return new StreamWriter(fs, new UTF8Encoding(false)) { AutoFlush = false };
        }
        catch (IOException)
        {
            fs.Dispose();
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            fs.Dispose();
            return null;
        }
    }

    /// <summary>True if the file ends in a line that was never newline-terminated (torn write from a crash).</summary>
    private bool TornLastLine()
    {
        try
        {
            using var file = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (file.Length == 0)
            {
                return false;
            }
            file.Seek(-1, SeekOrigin.End);
            return file.ReadByte() != '\n';
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private void MaybeRotate()
    {
        if (_lineCount < Config.MaxLogLines && DateTime.Now - _firstLineAt <= MaxAge)
        {
            return;
        }
        _writer?.Dispose();
        _writer = null;
        try
        {
            File.Move(_path, Path.Combine(Path.GetDirectoryName(_path)!, Config.RotatedLogFile), overwrite: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
        // Re-open re-baselines line count and age from disk; if the move above failed it just
        // re-reads the same file, so state stays consistent.
        _writer = Open();
    }

    /// <summary>
    /// (Re)establish the cap baseline from whatever is on disk: the first line's timestamp and
    /// the total line count. A torn write from a crash leaves a partial line; it counts too.
    /// </summary>
    private void ScanExisting()
    {
        _lineCount = 0;
        _firstLineAt = DateTime.Now;
        try
        {
            int lines;
            string? firstLine;
            using (var file = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                (lines, firstLine) = ReadScan(file);
            }
            if (lines == 0)
            {
                return;
            }
            _lineCount = lines;
            _firstLineAt = ParseTimestamp(firstLine) ?? new FileInfo(_path).LastWriteTime;
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static (int Lines, string? FirstLine) ReadScan(FileStream file)
    {
        using var reader = new StreamReader(file, new UTF8Encoding(false));
        string? firstLine = reader.ReadLine();
        if (firstLine is null)
        {
            return (0, null);
        }
        int lines = 1;
        int last = '\n'; // the newline that terminated the first line
        int c;
        while ((c = reader.Read()) != -1)
        {
            last = c;
            if (c == '\n')
            {
                lines++;
            }
        }
        if (last != '\n')
        {
            lines++; // trailing line without newline
        }
        return (lines, firstLine);
    }

    private static DateTime? ParseTimestamp(string? line)
    {
        if (line is null || line.Length < 21 || line[0] != '[')
        {
            return null;
        }
        return DateTime.TryParseExact(line.AsSpan(1, 19), TimestampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime ts)
            ? ts
            : (DateTime?)null;
    }
}
