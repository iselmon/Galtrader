using System.Collections.Concurrent;
using System.Text;
using Galtrader.Core;

namespace Galtrader.Tests;

/// <summary>
/// An ITerminal driven by a test: keys are queued (or produced on demand by a
/// prompt-answering callback) and all output is captured.
/// </summary>
public sealed class ScriptedTerminal : ITerminal
{
    private readonly BlockingCollection<int> _keys = new();
    private readonly StringBuilder _output = new();
    private readonly object _lock = new();
    private volatile bool _closed;
    private int _keysServed;

    public bool Utf8Boxes => false;
    public string RemoteName => "test";

    /// <summary>Called when no key is queued; return keys to type or null to report a timeout.</summary>
    public Func<string> OnEmpty { get; set; }

    /// <summary>Safety valve: after this many keys the terminal disconnects.</summary>
    public int MaxKeys { get; set; } = 20000;

    public string Output
    {
        get { lock (_lock) return _output.ToString(); }
    }

    public void Type(string text)
    {
        foreach (var ch in text) _keys.Add(ch == '\n' ? 13 : ch);
    }

    public void TypeLine(string text) => Type(text + "\r");

    public void Close() { _closed = true; _keys.Add(-99); }

    public void Write(string s)
    {
        lock (_lock) _output.Append(s);
    }

    public void Flush() { }

    public int ReadKey(int timeoutMs)
    {
        if (_closed) throw new DisconnectedException("script closed");
        if (_keysServed++ > MaxKeys) throw new DisconnectedException("too many keys");
        if (_keys.Count == 0 && OnEmpty != null)
        {
            var more = OnEmpty();
            if (more != null) Type(more);
        }
        if (_keys.TryTake(out int k, timeoutMs))
        {
            if (k == -99 || _closed) throw new DisconnectedException("script closed");
            return k;
        }
        return -1;
    }
}
