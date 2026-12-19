using System.Net.Sockets;
using System.Text;
using Galtrader.Core;

namespace Galtrader.Server;

/// <summary>
/// ITerminal over a TCP connection. Understands enough of the telnet protocol to
/// put a telnet client into character mode, and recognises the Galtrader.Client
/// hello line to switch on UTF-8 box drawing.
/// </summary>
public sealed class TcpTerminal : ITerminal, IDisposable
{
    private const byte IAC = 255, DONT = 254, DO = 253, WONT = 252, WILL = 251, SB = 250, SE = 240;
    private const byte OPT_ECHO = 1, OPT_SGA = 3;

    private readonly TcpClient _client;
    private readonly NetworkStream _stream;
    private readonly object _outLock = new();
    private readonly MemoryStream _out = new();
    private readonly byte[] _inBuf = new byte[4096];
    private int _inPos, _inLen;
    private bool _lastWasCr;
    private bool _closed;
    private readonly HashSet<int> _announced = new();   // options we already said WILL to

    public bool Utf8Boxes { get; private set; }
    public string RemoteName { get; }

    public TcpTerminal(TcpClient client)
    {
        _client = client;
        _client.NoDelay = true;
        _stream = client.GetStream();
        RemoteName = client.Client.RemoteEndPoint?.ToString() ?? "?";
    }

    /// <summary>Detect the client type and put telnet clients into character-at-a-time mode.</summary>
    public void Negotiate()
    {
        // wait briefly for the client's opening bytes
        if (_client.Client.Poll(400_000, SelectMode.SelectRead) && _client.Available > 0)
        {
            FillBuffer(0);
            if (_inLen - _inPos >= 8 && Encoding.ASCII.GetString(_inBuf, _inPos, 8) == "GTCLIENT")
            {
                // consume the hello line
                while (_inPos < _inLen && _inBuf[_inPos] != (byte)'\n') _inPos++;
                if (_inPos < _inLen) _inPos++;
                Utf8Boxes = true;
                return;
            }
        }
        // a telnet (or raw) client: ask for character mode and remote echo off
        Utf8Boxes = false;
        _announced.Add(OPT_ECHO);
        _announced.Add(OPT_SGA);
        WriteRaw(new byte[] { IAC, WILL, OPT_ECHO, IAC, WILL, OPT_SGA, IAC, DONT, 34 /* linemode */ });
    }

    public void Write(string s)
    {
        if (string.IsNullOrEmpty(s)) return;
        var bytes = Encoding.UTF8.GetBytes(s);
        lock (_outLock) _out.Write(bytes, 0, bytes.Length);
    }

    private void WriteRaw(byte[] bytes)
    {
        lock (_outLock) _out.Write(bytes, 0, bytes.Length);
        Flush();
    }

    public void Flush()
    {
        byte[] data;
        lock (_outLock)
        {
            if (_out.Length == 0) return;
            data = _out.ToArray();
            _out.SetLength(0);
        }
        try
        {
            _stream.Write(data, 0, data.Length);
            _stream.Flush();
        }
        catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException)
        {
            throw new DisconnectedException(ex.Message);
        }
    }

    /// <summary>Fill the input buffer; returns false on timeout. Throws when the peer is gone.</summary>
    private bool FillBuffer(int timeoutMs)
    {
        if (_inPos < _inLen) return true;
        if (_closed) throw new DisconnectedException();
        try
        {
            if (timeoutMs > 0 && !_client.Client.Poll(timeoutMs * 1000, SelectMode.SelectRead)) return false;
            if (timeoutMs > 0 && _client.Available == 0)
            {
                // Poll said readable but nothing available: the peer closed the connection
                throw new DisconnectedException();
            }
            int n = _stream.Read(_inBuf, 0, _inBuf.Length);
            if (n <= 0) throw new DisconnectedException();
            _inPos = 0;
            _inLen = n;
            return true;
        }
        catch (Exception ex) when (ex is IOException || ex is SocketException || ex is ObjectDisposedException)
        {
            throw new DisconnectedException(ex.Message);
        }
    }

    private int NextByte(int timeoutMs)
    {
        if (!FillBuffer(timeoutMs)) return -1;
        return _inBuf[_inPos++];
    }

    public int ReadKey(int timeoutMs)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        while (true)
        {
            int remaining = (int)Math.Max(1, deadline - Environment.TickCount64);
            int b = NextByte(remaining);
            if (b == -1) return -1;

            if (b == IAC)
            {
                int cmd = NextByte(2000);
                if (cmd == IAC) return -1;   // escaped 0xFF: not a key we care about
                if (cmd == SB)
                {
                    // sub-negotiation: skip to IAC SE
                    int prev = 0;
                    while (true)
                    {
                        int x = NextByte(2000);
                        if (x == -1) break;
                        if (prev == IAC && x == SE) break;
                        prev = x;
                    }
                    continue;
                }
                if (cmd == WILL || cmd == WONT || cmd == DO || cmd == DONT)
                {
                    int opt = NextByte(2000);
                    if (opt == -1) continue;
                    if (cmd == DO)
                    {
                        // we agree to echo and suppress-go-ahead, refuse anything else;
                        // an option we already announced is not re-announced (avoids loops)
                        if (opt == OPT_ECHO || opt == OPT_SGA)
                        {
                            if (_announced.Add(opt)) WriteRaw(new[] { IAC, WILL, (byte)opt });
                        }
                        else
                        {
                            WriteRaw(new[] { IAC, WONT, (byte)opt });
                        }
                    }
                    else if (cmd == WILL)
                    {
                        // let the client do SGA, refuse the rest (we never want client-side line mode/echo)
                        WriteRaw(new[] { IAC, opt == OPT_SGA ? DO : DONT, (byte)opt });
                    }
                }
                continue;
            }

            if (_lastWasCr && (b == 10 || b == 0))
            {
                _lastWasCr = false;
                continue;
            }
            _lastWasCr = b == 13;
            if (b == 13 || b == 10) return 13;

            if (b == 27)
            {
                // escape sequence (cursor keys etc.): swallow it
                int x = NextByte(50);
                if (x == '[' || x == 'O')
                {
                    while (true)
                    {
                        int y = NextByte(50);
                        if (y == -1 || (y >= 0x40 && y <= 0x7E)) break;
                    }
                }
                continue;
            }
            if (b >= 0x80) continue;        // non-ASCII input is ignored
            return b;
        }
    }

    public void Dispose()
    {
        _closed = true;
        try { _stream.Dispose(); } catch { }
        try { _client.Close(); } catch { }
    }
}
