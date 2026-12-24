using System.Net.Sockets;
using System.Text;

namespace Galtrader.ClientGui;

/// <summary>
/// TCP link to a Galactic Trader server. Received bytes are decoded as UTF-8 and handed
/// to <see cref="DataReceived"/> on a background thread; the owner marshals them to the
/// UI thread. Keystrokes are sent with <see cref="Send"/>.
/// </summary>
public sealed class ServerConnection : IDisposable
{
    private TcpClient _client;
    private NetworkStream _stream;
    private readonly object _sendLock = new();
    private volatile bool _closed;

    public string Host { get; private set; } = "";
    public int Port { get; private set; }
    public bool IsOpen => _stream != null && !_closed;

    /// <summary>Decoded text from the server (background thread).</summary>
    public event Action<string> DataReceived;
    /// <summary>The connection ended; the argument is a short reason (background thread).</summary>
    public event Action<string> Closed;

    /// <summary>Splits "host[:port]" into its parts; the port defaults to 6417.</summary>
    public static (string host, int port) ParseAddress(string address)
    {
        string a = (address ?? "").Trim();
        if (a.Length == 0) a = "localhost";
        int colon = a.LastIndexOf(':');
        if (colon > 0 && int.TryParse(a[(colon + 1)..], out var p) && p > 0 && p < 65536)
            return (a[..colon], p);
        return (a, 6417);
    }

    public async Task ConnectAsync(string host, int port, CancellationToken ct)
    {
        Host = host;
        Port = port;
        var client = new TcpClient();
        try
        {
            await client.ConnectAsync(host, port, ct).ConfigureAwait(false);
        }
        catch
        {
            client.Dispose();
            throw;
        }
        client.NoDelay = true;
        _client = client;
        _stream = client.GetStream();
        _closed = false;
        // announce ourselves so the server draws UTF-8 box characters and skips telnet negotiation
        Send(Encoding.ASCII.GetBytes("GTCLIENT 1\r\n"));
        var rx = new Thread(ReceiveLoop) { IsBackground = true, Name = "galtrader-rx" };
        rx.Start();
    }

    public void Send(byte[] bytes)
    {
        if (bytes == null || bytes.Length == 0) return;
        var stream = _stream;
        if (stream == null || _closed) return;
        try
        {
            lock (_sendLock) stream.Write(bytes, 0, bytes.Length);
        }
        catch (Exception ex)
        {
            Finish("send failed: " + ex.Message);
        }
    }

    private void ReceiveLoop()
    {
        var buf = new byte[8192];
        var chars = new char[8192];
        var decoder = Encoding.UTF8.GetDecoder();
        string reason = "closed by server";
        try
        {
            while (!_closed)
            {
                int n = _stream.Read(buf, 0, buf.Length);
                if (n <= 0) break;
                int c = decoder.GetChars(buf, 0, n, chars, 0);
                if (c > 0) DataReceived?.Invoke(new string(chars, 0, c));
            }
        }
        catch (Exception ex) when (!_closed)
        {
            reason = ex is IOException ? "connection lost" : ex.Message;
        }
        catch
        {
            reason = "disconnected";
        }
        Finish(reason);
    }

    private void Finish(string reason)
    {
        if (_closed) return;
        _closed = true;
        try { _client?.Close(); } catch { }
        Closed?.Invoke(reason);
    }

    public void Close() => Finish("disconnected");

    public void Dispose() => Close();
}
