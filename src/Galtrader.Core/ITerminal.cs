namespace Galtrader.Core;

/// <summary>
/// A character-cell terminal the game draws on. The server implements it over a
/// TCP socket; tests implement it with scripted keystrokes.
/// </summary>
public interface ITerminal
{
    /// <summary>True when the client can show UTF-8 box drawing characters.</summary>
    bool Utf8Boxes { get; }

    /// <summary>Queue raw (ANSI) output.</summary>
    void Write(string s);

    /// <summary>Push queued output to the client.</summary>
    void Flush();

    /// <summary>
    /// Read one keystroke. Returns the key code (13 = return, 127 = delete, 3 = CTRL-C ...)
    /// or -1 when nothing arrived within the timeout. Throws DisconnectedException
    /// when the client is gone.
    /// </summary>
    int ReadKey(int timeoutMs);

    /// <summary>Description of the remote end for logging.</summary>
    string RemoteName { get; }
}
