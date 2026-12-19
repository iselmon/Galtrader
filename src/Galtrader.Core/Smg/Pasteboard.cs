using System.Text;

namespace Galtrader.Core.Smg;

/// <summary>
/// A VMS SMG$ pasteboard: the 24x80 physical screen on which virtual displays are
/// pasted in z-order. Rendering is done by diffing against the last frame and
/// emitting ANSI/VT100 escape sequences to the terminal.
/// </summary>
public sealed class Pasteboard
{
    public const int Rows = 24;
    public const int Cols = 80;

    private sealed class Pasted
    {
        public VirtualDisplay Display;
        public int Row;   // position of the display's (1,1) on the pasteboard
        public int Col;
    }

    private readonly List<Pasted> _pasted = new();
    private readonly ITerminal _term;
    private readonly char[,] _frame = new char[Rows + 1, Cols + 1];
    private readonly Rendition[,] _frameAttr = new Rendition[Rows + 1, Cols + 1];
    private readonly char[,] _last = new char[Rows + 1, Cols + 1];
    private readonly Rendition[,] _lastAttr = new Rendition[Rows + 1, Cols + 1];
    private bool _forceFull = true;
    private int _batchDepth;
    private int _cursorRow = Rows, _cursorCol = 1;

    /// <summary>When set, nothing is sent to the terminal any more (client gone).</summary>
    public bool Muted { get; set; }

    public Pasteboard(ITerminal term)
    {
        _term = term;
        for (int r = 1; r <= Rows; r++)
            for (int c = 1; c <= Cols; c++)
            {
                _last[r, c] = '\0';
                _lastAttr[r, c] = Rendition.None;
            }
    }

    public IReadOnlyList<VirtualDisplay> PastedDisplays => _pasted.Select(p => p.Display).ToList();

    /// <summary>SMG$PASTE_VIRTUAL_DISPLAY - an already pasted display is brought to the top.</summary>
    public void Paste(VirtualDisplay d, int row, int col)
    {
        _pasted.RemoveAll(p => p.Display == d);
        _pasted.Add(new Pasted { Display = d, Row = row, Col = col });
    }

    /// <summary>SMG$REPASTE_VIRTUAL_DISPLAY</summary>
    public void Repaste(VirtualDisplay d, int row, int col) => Paste(d, row, col);

    /// <summary>SMG$UNPASTE_VIRTUAL_DISPLAY</summary>
    public void Unpaste(VirtualDisplay d)
    {
        _pasted.RemoveAll(p => p.Display == d);
    }

    public bool IsPasted(VirtualDisplay d) => _pasted.Any(p => p.Display == d);

    public void BeginUpdate() => _batchDepth++;

    public void EndUpdate(VirtualDisplay cursorDisplay = null)
    {
        if (_batchDepth > 0) _batchDepth--;
        if (_batchDepth == 0) Flush(cursorDisplay);
    }

    public void MarkDirty() { }

    /// <summary>SMG$RING_BELL</summary>
    public void RingBell()
    {
        if (!Muted) _term.Write("\a");
    }

    /// <summary>SMG$REPAINT_SCREEN</summary>
    public void FullRepaint()
    {
        _forceFull = true;
        Flush(null);
    }

    /// <summary>SMG$ERASE_PASTEBOARD</summary>
    public void EraseScreen()
    {
        _pasted.Clear();
        _forceFull = true;
    }

    private void Compose()
    {
        for (int r = 1; r <= Rows; r++)
            for (int c = 1; c <= Cols; c++)
            {
                _frame[r, c] = ' ';
                _frameAttr[r, c] = Rendition.None;
            }

        bool utf8 = _term.Utf8Boxes;
        char tl = utf8 ? '┌' : '+', tr = utf8 ? '┐' : '+', bl = utf8 ? '└' : '+', br = utf8 ? '┘' : '+';
        char hz = utf8 ? '─' : '-', vt = utf8 ? '│' : '|';

        foreach (var p in _pasted)
        {
            var d = p.Display;
            if (d.Border)
            {
                int top = p.Row - 1, bottom = p.Row + d.Rows, left = p.Col - 1, right = p.Col + d.Cols;
                for (int c = left; c <= right; c++)
                {
                    char ch = c == left ? tl : c == right ? tr : hz;
                    Put(top, c, ch, Rendition.None);
                    ch = c == left ? bl : c == right ? br : hz;
                    Put(bottom, c, ch, Rendition.None);
                }
                for (int r = p.Row; r < bottom; r++)
                {
                    Put(r, left, vt, Rendition.None);
                    Put(r, right, vt, Rendition.None);
                }
                if (!string.IsNullOrEmpty(d.Label))
                {
                    string label = d.Label.Length > d.Cols - 2 ? d.Label.Substring(0, d.Cols - 2) : d.Label;
                    int start = p.Col + (d.Cols - label.Length) / 2;
                    for (int i = 0; i < label.Length; i++) Put(top, start + i, label[i], d.LabelAttr);
                }
            }
            for (int r = 1; r <= d.Rows; r++)
                for (int c = 1; c <= d.Cols; c++)
                    Put(p.Row + r - 1, p.Col + c - 1, d.CharAt(r, c), d.DefaultAttr | d.AttrAt(r, c));
        }
    }

    private void Put(int r, int c, char ch, Rendition a)
    {
        if (r < 1 || r > Rows || c < 1 || c > Cols) return;
        _frame[r, c] = ch;
        _frameAttr[r, c] = a;
    }

    /// <summary>Where the given display's cursor sits on the physical screen.</summary>
    private bool CursorOf(VirtualDisplay d, out int row, out int col)
    {
        row = _cursorRow; col = _cursorCol;
        var p = _pasted.LastOrDefault(x => x.Display == d);
        if (p == null) return false;
        row = Math.Clamp(p.Row + d.CurRow - 1, 1, Rows);
        col = Math.Clamp(p.Col + d.CurCol - 1, 1, Cols);
        return true;
    }

    /// <summary>Render the composed frame to the terminal (only changed cells).</summary>
    public void Flush(VirtualDisplay cursorDisplay)
    {
        if (_batchDepth > 0 || Muted) return;
        if (cursorDisplay != null && CursorOf(cursorDisplay, out int cr, out int cc))
        {
            _cursorRow = cr;
            _cursorCol = cc;
        }
        // Always recompose: text written inside a pasted display does not notify the
        // pasteboard, and composing 24x80 cells is cheap. Only changed cells are sent.
        Compose();
        var sb = new StringBuilder();
        if (_forceFull) sb.Append("\x1b[0m\x1b[2J\x1b[H");
        Rendition cur = Rendition.None;
        sb.Append("\x1b[0m");
        for (int r = 1; r <= Rows; r++)
        {
            int c = 1;
            while (c <= Cols)
            {
                if (!_forceFull && _frame[r, c] == _last[r, c] && _frameAttr[r, c] == _lastAttr[r, c]) { c++; continue; }
                // start of a changed run: find its end (allow small unchanged gaps to coalesce)
                int end = c;
                int scan = c;
                while (scan <= Cols)
                {
                    bool changed = _forceFull || _frame[r, scan] != _last[r, scan] || _frameAttr[r, scan] != _lastAttr[r, scan];
                    if (changed) { end = scan; scan++; }
                    else
                    {
                        int gap = 0;
                        while (scan + gap <= Cols && !(_forceFull || _frame[r, scan + gap] != _last[r, scan + gap] || _frameAttr[r, scan + gap] != _lastAttr[r, scan + gap])) gap++;
                        if (scan + gap > Cols || gap > 4) break;
                        scan += gap;
                    }
                }
                sb.Append($"\x1b[{r};{c}H");
                for (int k = c; k <= end; k++)
                {
                    if (r == Rows && k == Cols) break;  // never write the bottom-right cell: some terminals scroll
                    var a = _frameAttr[r, k];
                    if (a != cur)
                    {
                        sb.Append("\x1b[0");
                        if ((a & Rendition.Bold) != 0) sb.Append(";1");
                        if ((a & Rendition.Blink) != 0) sb.Append(";5");
                        if ((a & Rendition.Reverse) != 0) sb.Append(";7");
                        sb.Append('m');
                        cur = a;
                    }
                    sb.Append(_frame[r, k]);
                }
                c = end + 1;
            }
        }
        sb.Append("\x1b[0m");
        sb.Append($"\x1b[{_cursorRow};{_cursorCol}H");
        for (int r = 1; r <= Rows; r++)
            for (int c = 1; c <= Cols; c++)
            {
                _last[r, c] = _frame[r, c];
                _lastAttr[r, c] = _frameAttr[r, c];
            }
        _forceFull = false;
        _term.Write(sb.ToString());
        _term.Flush();
    }

    /// <summary>Text of a screen row as last composed (for tests).</summary>
    public string ScreenRow(int row)
    {
        Compose();
        var chars = new char[Cols];
        for (int c = 1; c <= Cols; c++) chars[c - 1] = _frame[row, c];
        return new string(chars);
    }

    public string ScreenText()
    {
        var sb = new StringBuilder();
        for (int r = 1; r <= Rows; r++) sb.AppendLine(ScreenRow(r).TrimEnd());
        return sb.ToString();
    }
}
