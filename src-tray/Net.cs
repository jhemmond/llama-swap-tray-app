using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace LlamaSwapTray;

internal static class Net
{
    private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(60) };

    /// <summary>POSTs an empty body; returns the HTTP status and response body. Throws on transport failure.</summary>
    public static (int Status, string Body) HttpPost(string url)
    {
        using HttpResponseMessage resp =
            _http.PostAsync(url, new ByteArrayContent(Array.Empty<byte>())).GetAwaiter().GetResult();
        string body = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        return ((int)resp.StatusCode, body);
    }

    /// <summary>
    /// Connects to the SSE event stream, reads the initial pauseChanged snapshot, and returns
    /// the pause state; null if the state cannot be determined.
    /// </summary>
    public static bool? GetPauseState(string eventsUrl)
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            using HttpResponseMessage resp = client.Send(new HttpRequestMessage(HttpMethod.Get, eventsUrl));
            if (!resp.IsSuccessStatusCode)
            {
                return null;
            }
            using var reader = new StreamReader(
                resp.Content.ReadAsStream(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true, 4096, leaveOpen: false);
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                if (!line.Contains("pauseChanged", StringComparison.Ordinal))
                {
                    continue;
                }
                return ParsePaused(line);
            }
            return null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Extracts the pause value from a pauseChanged SSE line or a {"paused":bool} response body.
    /// Handles both plain and escaped JSON (the SSE data field is a JSON string).
    /// </summary>
    public static bool? ParsePaused(string text)
    {
        int i = text.IndexOf("paused", StringComparison.Ordinal);
        if (i < 0)
        {
            return null;
        }
        string tail = text[(i + "paused".Length)..];
        int t = tail.IndexOf("true", StringComparison.Ordinal);
        int f = tail.IndexOf("false", StringComparison.Ordinal);
        if (t < 0 && f < 0)
        {
            return null;
        }
        return f < 0 || (t >= 0 && t < f);
    }

    public static bool PortListening(string hostPort, int timeoutMs = 300)
    {
        int i = hostPort.LastIndexOf(':');
        if (i < 0 || i == hostPort.Length - 1)
        {
            return false;
        }
        string host = hostPort[..i];
        if (host is "0.0.0.0" or "*")
        {
            host = "127.0.0.1";
        }
        if (!int.TryParse(hostPort[(i + 1)..], out int port))
        {
            return false;
        }
        try
        {
            using var client = new TcpClient();
            return client.ConnectAsync(host, port).Wait(timeoutMs);
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// IPv4 address of the first up Ethernet/Wi-Fi adapter (the machine's LAN IP),
    /// or null if there is none.
    /// </summary>
    public static string? GetLanIpv4()
    {
        foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up)
            {
                continue;
            }
            if (ni.NetworkInterfaceType is not (NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211))
            {
                continue;
            }
            foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
            {
                if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                {
                    return ua.Address.ToString();
                }
            }
        }
        return null;
    }
}
