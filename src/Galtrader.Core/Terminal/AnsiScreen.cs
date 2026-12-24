using System.Text;

namespace Galtrader.Core.Terminal;

/// <summary>Character attributes a cell can carry (the server only uses bold, blink and reverse).</summary>
[Flags]
public enum CellAttr : byte
{
    None = 0,
    Bold = 1,
    Blink = 2,
    Reverse = 4,
    Underline = 8,
}

/// <summary>
/// A small VT100/ANSI terminal emulator: a fixed grid of character cells, a cursor and a
/// parser for the escape sequences the Galactic Trader server sends (cursor positioning,
/// erase, SGR 0/1/5/7, CR, LF, BS, BEL). Unknown sequences are ignored. The class has no
/// UI dependency so it can be unit-tested and reused by any front end.
/// </summary>
public sealed class AnsiScreen
{
    public int Rows { get; }
    public int Cols { get; }

    private readonly char[,] _chars;
    private readonly CellAttr[,] _attrs;

    /// <summary>1-based cursor position.</summary>
    public int CursorRow { get; private set; } = 1;
    public int CursorCol { get; private set; } = 1;
    public bool CursorVisible { get; private set; } = true;

    private CellAttr _current = CellAttr.None;

    // parser state
    private enum State { Text, Escape, Csi }
    private State _state = State.Text;
    private readonly StringBuilder _params = new();
    private bool _privateCsi;

    /// <summary>Raised after Feed() changed anything on the screen.</summary>
    public event Action Changed;
    /// <summary>Raised for each BEL character.</summary>
    public event Action Bell;

    public AnsiScreen(int rows = 24, int cols = 80)
    {
        Rows = rows;
        Cols = cols;
        _chars = new char[rows + 1, cols + 1];
        _attrs = new CellAttr[rows + 1, cols + 1];
        Clear();
    }

    public char CharAt(int row, int col) => _chars[row, col];
    public CellAttr AttrAt(int row, int col) => _attrs[row, col];

    /// <summary>The text of one row (1-based), with trailing spaces trimmed.</summary>
    public string RowText(int row)
    {
        var sb = new StringBuilder(Cols);
        for (int c = 1; c <= Cols; c++) sb.Append(_chars[row, c]);
        return sb.ToString().TrimEnd();
    }

    /// <summary>The whole screen as text, one line per row.</summary>
    public string ScreenText()
    {
        var sb = new StringBuilder();
        for (int r = 1; r <= Rows; r++) sb.Append(RowText(r)).Append('\n');
        return sb.ToString();
    }

    public void Clear()
    {
        for (int r = 1; r <= Rows; r++)
            for (int c = 1; c <= Cols; c++)
            {
                _chars[r, c] = ' ';
                _attrs[r, c] = CellAttr.None;
            }
    }

    /// <summary>Process a chunk of decoded text from the server.</summary>
    public void Feed(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        foreach (char ch in text) Process(ch);
        Changed?.Invoke();
    }

    private void Process(char ch)
    {
        switch (_state)
        {
            case State.Text:
                ProcessText(ch);
                break;
            case State.Escape:
                if (ch == '[')
                {
                    _state = State.Csi;
                    _params.Clear();
                    _privateCsi = false;
                }
                else if (ch == 'c')
                {
                    // RIS - full reset
                    Clear();
                    CursorRow = 1; CursorCol = 1; _current = CellAttr.None;
                    _state = State.Text;
                }
                else
                {
                    // ESC 7 / ESC 8 / ESC ( B and friends: ignore the single following byte
                    _state = State.Text;
                }
                break;
            case State.Csi:
                if (ch == '?' && _params.Length == 0) { _privateCsi = true; break; }
                if ((ch >= '0' && ch <= '9') || ch == ';')
                {
                    if (_params.Length < 32) _params.Append(ch);
                    break;
                }
                if (ch >= 0x40 && ch <= 0x7e)
                {
                    ExecuteCsi(ch);
                    _state = State.Text;
                }
                else if (ch < 0x20)
                {
                    // control characters are executed even inside a sequence
                    ProcessText(ch);
                }
                // other intermediate bytes (space, !, " ...) are ignored
                break;
        }
    }

    private void ProcessText(char ch)
    {
        switch (ch)
        {
            case '\x1b':
                _state = State.Escape;
                return;
            case '\r':
                CursorCol = 1;
                return;
            case '\n':
            case '\v':
            case '\f':
                LineFeed();
                return;
            case '\b':
                if (CursorCol > 1) CursorCol--;
                return;
            case '\a':
                Bell?.Invoke();
                return;
            case '\t':
                CursorCol = Math.Min(Cols, ((CursorCol - 1) / 8 + 1) * 8 + 1);
                return;
            case '\0':
            case '\x7f':
                return;
        }
        if (ch < ' ') return;
        Put(ch);
    }

    private void Put(char ch)
    {
        if (CursorCol > Cols)
        {
            // wrap (the server never relies on this, but telnet text might)
            CursorCol = 1;
            LineFeed();
        }
        _chars[CursorRow, CursorCol] = ch;
        _attrs[CursorRow, CursorCol] = _current;
        CursorCol++;
    }

    private void LineFeed()
    {
        if (CursorRow < Rows) { CursorRow++; return; }
        // scroll up one line
        for (int r = 1; r < Rows; r++)
            for (int c = 1; c <= Cols; c++)
            {
                _chars[r, c] = _chars[r + 1, c];
                _attrs[r, c] = _attrs[r + 1, c];
            }
        for (int c = 1; c <= Cols; c++)
        {
            _chars[Rows, c] = ' ';
            _attrs[Rows, c] = CellAttr.None;
        }
    }

    private int[] Params(int defaultValue)
    {
        if (_params.Length == 0) return new[] { defaultValue };
        var parts = _params.ToString().Split(';');
        var result = new int[parts.Length];
        for (int i = 0; i < parts.Length; i++)
            result[i] = parts[i].Length == 0 ? defaultValue : int.TryParse(parts[i], out var v) ? v : defaultValue;
        return result;
    }

    private void ExecuteCsi(char final)
    {
        if (_privateCsi)
        {
            // ESC[?25h / ESC[?25l show and hide the cursor; everything else is ignored
            var p = Params(0);
            if (p[0] == 25)
            {
                if (final == 'h') CursorVisible = true;
                else if (final == 'l') CursorVisible = false;
            }
            return;
        }
        switch (final)
        {
            case 'H':
            case 'f':
            {
                var p = Params(1);
                int row = p[0] < 1 ? 1 : p[0];
                int col = p.Length > 1 && p[1] >= 1 ? p[1] : 1;
                CursorRow = Math.Clamp(row, 1, Rows);
                CursorCol = Math.Clamp(col, 1, Cols);
                break;
            }
            case 'A': CursorRow = Math.Max(1, CursorRow - Math.Max(1, Params(1)[0])); break;
            case 'B': CursorRow = Math.Min(Rows, CursorRow + Math.Max(1, Params(1)[0])); break;
            case 'C': CursorCol = Math.Min(Cols, CursorCol + Math.Max(1, Params(1)[0])); break;
            case 'D': CursorCol = Math.Max(1, CursorCol - Math.Max(1, Params(1)[0])); break;
            case 'G': CursorCol = Math.Clamp(Params(1)[0], 1, Cols); break;
            case 'd': CursorRow = Math.Clamp(Params(1)[0], 1, Rows); break;
            case 'J':
            {
                int mode = Params(0)[0];
                if (mode == 2 || mode == 3)
                {
                    Clear();
                }
                else if (mode == 0)
                {
                    EraseRange(CursorRow, Math.Min(CursorCol, Cols), Rows, Cols);
                }
                else if (mode == 1)
                {
                    EraseRange(1, 1, CursorRow, Math.Min(CursorCol, Cols));
                }
                break;
            }
            case 'K':
            {
                int mode = Params(0)[0];
                int c0 = mode == 0 ? Math.Min(CursorCol, Cols) : 1;
                int c1 = mode == 1 ? Math.Min(CursorCol, Cols) : Cols;
                for (int c = c0; c <= c1; c++)
                {
                    _chars[CursorRow, c] = ' ';
                    _attrs[CursorRow, c] = CellAttr.None;
                }
                break;
            }
            case 'm':
            {
                foreach (int p in Params(0))
                {
                    switch (p)
                    {
                        case 0: _current = CellAttr.None; break;
                        case 1: _current |= CellAttr.Bold; break;
                        case 4: _current |= CellAttr.Underline; break;
                        case 5: _current |= CellAttr.Blink; break;
                        case 7: _current |= CellAttr.Reverse; break;
                        case 22: _current &= ~CellAttr.Bold; break;
                        case 24: _current &= ~CellAttr.Underline; break;
                        case 25: _current &= ~CellAttr.Blink; break;
                        case 27: _current &= ~CellAttr.Reverse; break;
                        // colours are accepted and ignored: the game is monochrome
                    }
                }
                break;
            }
            // anything else (scroll regions, device queries ...) is ignored
        }
    }

    private void EraseRange(int r0, int c0, int r1, int c1)
    {
        for (int r = r0; r <= r1; r++)
        {
            int start = r == r0 ? c0 : 1;
            int end = r == r1 ? c1 : Cols;
            for (int c = start; c <= end; c++)
            {
                _chars[r, c] = ' ';
                _attrs[r, c] = CellAttr.None;
            }
        }
    }
}
