namespace Galtrader.Core.Smg;

[Flags]
public enum Rendition : byte
{
    None = 0,
    Bold = 1,
    Reverse = 2,
    Blink = 4
}

/// <summary>
/// A VMS SMG$ virtual display: a rectangle of character cells with its own cursor,
/// optional border and label, and scrolling PUT_LINE semantics.
/// </summary>
public sealed class VirtualDisplay
{
    public int Rows { get; }
    public int Cols { get; }
    public bool Border { get; }
    public Rendition DefaultAttr { get; }
    public string Label { get; private set; }
    public Rendition LabelAttr { get; private set; }
    public string Name { get; }

    public int CurRow { get; private set; } = 1;
    public int CurCol { get; private set; } = 1;

    private readonly char[,] _chars;
    private readonly Rendition[,] _attrs;
    private bool _pendingScroll;

    public VirtualDisplay(string name, int rows, int cols, bool border = false, Rendition defaultAttr = Rendition.None)
    {
        Name = name;
        Rows = rows;
        Cols = cols;
        Border = border;
        DefaultAttr = defaultAttr;
        _chars = new char[rows + 1, cols + 1];
        _attrs = new Rendition[rows + 1, cols + 1];
        Erase();
    }

    public char CharAt(int row, int col) => _chars[row, col];
    public Rendition AttrAt(int row, int col) => _attrs[row, col];

    /// <summary>SMG$LABEL_BORDER</summary>
    public void LabelBorder(string text, Rendition attr)
    {
        Label = text;
        LabelAttr = attr;
    }

    /// <summary>SMG$ERASE_DISPLAY: clear everything and home the cursor.</summary>
    public void Erase()
    {
        for (int r = 1; r <= Rows; r++)
            for (int c = 1; c <= Cols; c++)
            {
                _chars[r, c] = ' ';
                _attrs[r, c] = Rendition.None;
            }
        CurRow = 1;
        CurCol = 1;
        _pendingScroll = false;
    }

    /// <summary>SMG$SET_CURSOR_ABS</summary>
    public void SetCursorAbs(int row, int col)
    {
        CurRow = Math.Clamp(row, 1, Rows);
        CurCol = Math.Clamp(col, 1, Cols);
        _pendingScroll = false;
    }

    private void ScrollUp()
    {
        for (int r = 1; r < Rows; r++)
            for (int c = 1; c <= Cols; c++)
            {
                _chars[r, c] = _chars[r + 1, c];
                _attrs[r, c] = _attrs[r + 1, c];
            }
        for (int c = 1; c <= Cols; c++)
        {
            _chars[Rows, c] = ' ';
            _attrs[Rows, c] = Rendition.None;
        }
    }

    /// <summary>
    /// SMG$PUT_LINE: write text at the cursor, clear the remainder of the line and
    /// advance to the next line, scrolling when the display is full.
    /// </summary>
    public void PutLine(string text, Rendition attr = Rendition.None)
    {
        text ??= "";
        if (_pendingScroll)
        {
            ScrollUp();
            CurRow = Rows;
            _pendingScroll = false;
        }
        int col = CurCol;
        for (int i = 0; i < text.Length && col <= Cols; i++, col++)
        {
            _chars[CurRow, col] = text[i];
            _attrs[CurRow, col] = attr;
        }
        for (; col <= Cols; col++)
        {
            _chars[CurRow, col] = ' ';
            _attrs[CurRow, col] = Rendition.None;
        }
        CurCol = 1;
        if (CurRow >= Rows)
        {
            CurRow = Rows;
            _pendingScroll = true;
        }
        else
        {
            CurRow++;
        }
    }

    /// <summary>SMG$PUT_CHARS: write text at a position without disturbing the rest of the line.</summary>
    public void PutChars(string text, int row, int col, Rendition attr = Rendition.None)
    {
        text ??= "";
        if (row < 1 || row > Rows) return;
        for (int i = 0; i < text.Length; i++)
        {
            int c = col + i;
            if (c < 1 || c > Cols) continue;
            _chars[row, c] = text[i];
            _attrs[row, c] = attr;
        }
        CurRow = row;
        CurCol = Math.Clamp(col + text.Length, 1, Cols);
        _pendingScroll = false;
    }

    /// <summary>Text of one row, for tests and diagnostics.</summary>
    public string RowText(int row)
    {
        var chars = new char[Cols];
        for (int c = 1; c <= Cols; c++) chars[c - 1] = _chars[row, c];
        return new string(chars);
    }
}
