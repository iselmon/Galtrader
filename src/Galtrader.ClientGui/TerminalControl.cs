using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Galtrader.Core.Terminal;

namespace Galtrader.ClientGui;

/// <summary>
/// Draws an <see cref="AnsiScreen"/> as an 80x24 grid of monospaced cells and turns
/// keyboard input into the bytes the server expects.
/// </summary>
public sealed class TerminalControl : Control
{
    public const double MinFontSize = 8;
    public const double MaxFontSize = 40;
    private const double Pad = 6;

    public AnsiScreen Screen { get; } = new();

    /// <summary>Bytes to send to the server.</summary>
    public event Action<byte[]> KeyBytes;
    /// <summary>Raised when the font size changed through the keyboard.</summary>
    public event Action FontSizeChanged;

    private double _fontSize = 16;
    private readonly FontFamily _fontFamily = PickFontFamily();
    private Typeface _normal;
    private Typeface _bold;
    private double _cellW = 10;
    private double _cellH = 20;
    private double _baselineY;

    private readonly DispatcherTimer _blinkTimer;
    private bool _blinkOn = true;
    private bool _showBlinkText = true;

    // colours: a classic phosphor-ish look
    private static readonly IBrush Background = new SolidColorBrush(Color.Parse("#000000"));
    private static readonly IBrush Foreground = new SolidColorBrush(Color.Parse("#D2D2C8"));
    private static readonly IBrush BoldForeground = new SolidColorBrush(Color.Parse("#FFFFFF"));
    private static readonly IPen CursorPen = new Pen(new SolidColorBrush(Color.Parse("#D2D2C8")), 1);

    public TerminalControl()
    {
        Focusable = true;
        ClipToBounds = true;
        Cursor = new Cursor(StandardCursorType.Ibeam);
        UpdateTypefaces();
        Screen.Changed += () => Dispatcher.UIThread.Post(InvalidateVisual, DispatcherPriority.Render);
        _blinkTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, (_, _) =>
        {
            _blinkOn = !_blinkOn;
            // text with the blink attribute flashes at half the cursor rate
            if (_blinkOn) _showBlinkText = !_showBlinkText;
            InvalidateVisual();
        });
        _blinkTimer.Start();
    }

    public double FontSize
    {
        get => _fontSize;
        set
        {
            double v = Math.Clamp(value, MinFontSize, MaxFontSize);
            if (Math.Abs(v - _fontSize) < 0.01) return;
            _fontSize = v;
            UpdateTypefaces();
            InvalidateMeasure();
            InvalidateVisual();
            FontSizeChanged?.Invoke();
        }
    }

    private static FontFamily PickFontFamily()
    {
        if (OperatingSystem.IsWindows()) return new FontFamily("Cascadia Mono, Consolas, Lucida Console, Courier New");
        if (OperatingSystem.IsMacOS()) return new FontFamily("Menlo, Monaco, Courier New");
        return new FontFamily("DejaVu Sans Mono, Liberation Mono, Noto Sans Mono, FreeMono, monospace");
    }

    private void UpdateTypefaces()
    {
        _normal = new Typeface(_fontFamily, FontStyle.Normal, FontWeight.Normal);
        _bold = new Typeface(_fontFamily, FontStyle.Normal, FontWeight.Bold);
        var probe = new FormattedText("M", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, _normal, _fontSize, Foreground);
        _cellW = Math.Ceiling(probe.WidthIncludingTrailingWhitespace);
        _cellH = Math.Ceiling(probe.Height);
        _baselineY = probe.Baseline;
    }

    protected override Size MeasureOverride(Size availableSize)
        => new(Screen.Cols * _cellW + 2 * Pad, Screen.Rows * _cellH + 2 * Pad);

    public Size PreferredSize => new(Screen.Cols * _cellW + 2 * Pad, Screen.Rows * _cellH + 2 * Pad);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Dispatcher.UIThread.Post(() => Focus());
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        e.Handled = true;
    }

    protected override void OnGotFocus(GotFocusEventArgs e) { base.OnGotFocus(e); InvalidateVisual(); }
    protected override void OnLostFocus(RoutedEventArgs e) { base.OnLostFocus(e); InvalidateVisual(); }

    // ------------------------------------------------------------------ rendering

    public override void Render(DrawingContext ctx)
    {
        ctx.FillRectangle(Background, new Rect(Bounds.Size));
        // centre the grid when the window is larger than needed
        double gridW = Screen.Cols * _cellW, gridH = Screen.Rows * _cellH;
        double ox = Math.Max(Pad, (Bounds.Width - gridW) / 2);
        double oy = Math.Max(Pad, (Bounds.Height - gridH) / 2);

        var sb = new StringBuilder(Screen.Cols);
        for (int r = 1; r <= Screen.Rows; r++)
        {
            double y = oy + (r - 1) * _cellH;
            int c = 1;
            while (c <= Screen.Cols)
            {
                var attr = Screen.AttrAt(r, c);
                char first = Screen.CharAt(r, c);
                bool ascii = first < 0x80;
                int end = c;
                while (end + 1 <= Screen.Cols && Screen.AttrAt(r, end + 1) == attr && (Screen.CharAt(r, end + 1) < 0x80) == ascii)
                    end++;
                // reverse video background for the run
                bool reverse = (attr & CellAttr.Reverse) != 0;
                double x = ox + (c - 1) * _cellW;
                if (reverse)
                    ctx.FillRectangle((attr & CellAttr.Bold) != 0 ? BoldForeground : Foreground, new Rect(x, y, (end - c + 1) * _cellW, _cellH));
                bool visible = (attr & CellAttr.Blink) == 0 || _showBlinkText;
                if (visible)
                {
                    IBrush brush = reverse ? Background : (attr & CellAttr.Bold) != 0 ? BoldForeground : Foreground;
                    var face = (attr & CellAttr.Bold) != 0 ? _bold : _normal;
                    if (ascii)
                    {
                        sb.Clear();
                        for (int k = c; k <= end; k++) sb.Append(Screen.CharAt(r, k));
                        string text = sb.ToString();
                        if (text.Trim().Length > 0)
                        {
                            var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, _fontSize, brush);
                            if ((attr & CellAttr.Underline) != 0) ft.SetTextDecorations(TextDecorations.Underline);
                            ctx.DrawText(ft, new Point(x, y));
                        }
                    }
                    else
                    {
                        // box-drawing and other non-ASCII glyphs may come from a fallback font with
                        // a different advance, so place each one in its own cell
                        for (int k = c; k <= end; k++)
                        {
                            var ft = new FormattedText(Screen.CharAt(r, k).ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, _fontSize, brush);
                            double dx = (_cellW - ft.WidthIncludingTrailingWhitespace) / 2;
                            ctx.DrawText(ft, new Point(ox + (k - 1) * _cellW + dx, y));
                        }
                    }
                }
                c = end + 1;
            }
        }

        // cursor
        if (Screen.CursorVisible)
        {
            double cx = ox + (Screen.CursorCol - 1) * _cellW;
            double cy = oy + (Screen.CursorRow - 1) * _cellH;
            var cell = new Rect(cx, cy, _cellW, _cellH);
            if (IsFocused)
            {
                if (_blinkOn)
                {
                    ctx.FillRectangle(Foreground, cell);
                    char ch = Screen.CharAt(Screen.CursorRow, Screen.CursorCol);
                    if (ch > ' ')
                    {
                        var ft = new FormattedText(ch.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, _normal, _fontSize, Background);
                        ctx.DrawText(ft, new Point(cx, cy));
                    }
                }
            }
            else
            {
                ctx.DrawRectangle(CursorPen, cell.Deflate(0.5));
            }
        }
    }

    // ------------------------------------------------------------------ keyboard

    protected override void OnKeyDown(KeyEventArgs e)
    {
        bool ctrl = (e.KeyModifiers & KeyModifiers.Control) != 0;
        bool meta = (e.KeyModifiers & KeyModifiers.Meta) != 0;   // Command on macOS

        // font size: Ctrl/Cmd + plus, minus, 0
        if (ctrl || meta)
        {
            switch (e.Key)
            {
                case Key.OemPlus:
                case Key.Add:
                    FontSize += 1; e.Handled = true; return;
                case Key.OemMinus:
                case Key.Subtract:
                    FontSize -= 1; e.Handled = true; return;
                case Key.D0:
                case Key.NumPad0:
                    FontSize = 16; e.Handled = true; return;
            }
        }
        if (ctrl)
        {
            switch (e.Key)
            {
                case Key.C: Emit(3); e.Handled = true; return;    // CTRL-C: the game's interrupt (see manual)
                case Key.W: Emit(23); e.Handled = true; return;   // repaint
                case Key.L: Emit(12); e.Handled = true; return;   // repaint
            }
        }
        switch (e.Key)
        {
            case Key.Enter:
                Emit(13); e.Handled = true; return;
            case Key.Back:
                Emit(127); e.Handled = true; return;
            case Key.Tab:
            case Key.Escape:
            case Key.Up:
            case Key.Down:
            case Key.Left:
            case Key.Right:
            case Key.Home:
            case Key.End:
            case Key.PageUp:
            case Key.PageDown:
            case Key.Insert:
            case Key.Delete:
                e.Handled = true; return;        // the game has no use for these
        }
        base.OnKeyDown(e);
    }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        if (!string.IsNullOrEmpty(e.Text))
        {
            var bytes = new List<byte>();
            foreach (char ch in e.Text)
                if (ch >= ' ' && ch <= '~') bytes.Add((byte)ch);
            if (bytes.Count > 0) KeyBytes?.Invoke(bytes.ToArray());
            e.Handled = true;
        }
        base.OnTextInput(e);
    }

    /// <summary>Send pasted or typed text as individual keystrokes (printable ASCII and RETURN only).</summary>
    public void SendText(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        var bytes = new List<byte>();
        foreach (char ch in text)
        {
            if (ch == '\n' || ch == '\r') { if (bytes.Count == 0 || bytes[^1] != 13) bytes.Add(13); }
            else if (ch >= ' ' && ch <= '~') bytes.Add((byte)ch);
        }
        if (bytes.Count > 0) KeyBytes?.Invoke(bytes.ToArray());
    }

    private void Emit(byte b) => KeyBytes?.Invoke(new[] { b });
}
