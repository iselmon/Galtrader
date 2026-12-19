using System.Text;
using Galtrader.Core.Smg;

namespace Galtrader.Core;

/// <summary>
/// Port of display.bas (Stephan Meier, 10/87). Each method corresponds to one of
/// the dmode cases of the original DISPLAY subroutine; the number is noted in the
/// comment. The variables of the (dstatus) common block are properties here.
/// </summary>
public sealed class Display
{
    private readonly ITerminal _term;
    public Pasteboard Pb { get; }

    private readonly VirtualDisplay _scanner, _control, _status, _trade, _planet, _text, _manual, _big, _io, _error;

    // ---- common (dstatus) ----
    public string PName { get; set; } = "";        // 7 chars on the control panel
    public double Ring { get; set; }
    public double Ray { get; set; }
    public int RowPos { get; set; }
    public int ColPos { get; set; }
    public bool ScannerDisplayed { get; private set; }
    public double DPos { get; set; }
    public double DEnergy { get; set; }
    public double DDir { get; set; }
    public double DCredits { get; set; }
    public double DFuel { get; set; }
    public double DMissiles { get; set; }
    public int Cloak { get; set; }
    public int Lsj { get; set; }
    public int Ecm { get; set; }

    private int _scrollOk;
    private bool _pendingError;

    /// <summary>Called roughly twice a second while waiting for a key (used to deliver comlink traffic).</summary>
    public Action OnIdle { get; set; }
    public int IdlePollMs { get; set; } = 500;

    /// <summary>
    /// Called right before the terminal blocks waiting for a key. The game uses it to
    /// release its record locks so other traders are never stalled by someone reading
    /// a --More-- prompt.
    /// </summary>
    public Action BeforeBlockingRead { get; set; }

    /// <summary>Transcript of everything written to the windows, for tests and logging.</summary>
    public StringBuilder Transcript { get; } = new();

    /// <summary>Thread-safe snapshot of the transcript.</summary>
    public string TranscriptText
    {
        get { lock (Transcript) return Transcript.ToString(); }
    }

    /// <summary>The prompt currently (or last) waiting for input; "--More--" while paging.</summary>
    public string LastPrompt { get; private set; }

    /// <summary>Stop talking to the terminal (the client has gone away).</summary>
    public void Mute() => Pb.Muted = true;

    public Display(ITerminal term)
    {
        _term = term;
        Pb = new Pasteboard(term);
        // case 2: set up smg environment
        _scanner = new VirtualDisplay("scanner", 11, 58, border: true, defaultAttr: Rendition.Reverse);
        _scanner.LabelBorder("Scanner Display", Rendition.Bold | Rendition.Reverse);
        _control = new VirtualDisplay("control", 11, 19, border: true);
        _control.PutLine("CONDTION:");
        _control.PutLine("LANDING COMP:");
        _control.PutLine("DAMAGE REPORT:");
        _control.PutLine("");
        _control.PutLine("");
        _control.PutLine("PLANET:");
        _control.PutLine("RING:");
        _control.PutLine("RAY:");
        _control.PutLine("CLOAK:");
        _control.PutLine("LSJ:");
        _control.PutLine("ECM:");
        _control.LabelBorder("Control", Rendition.Bold);
        _status = new VirtualDisplay("status", 1, 80, defaultAttr: Rendition.Reverse);
        _trade = new VirtualDisplay("trade", 14, 78, border: true);
        _planet = new VirtualDisplay("planet", 14, 32, border: true);
        _planet.LabelBorder("Planet Info", Rendition.Bold);
        _text = new VirtualDisplay("text", 5, 80);
        _manual = new VirtualDisplay("manual", 8, 80);
        _big = new VirtualDisplay("big", 21, 80);
        _io = new VirtualDisplay("io", 2, 80);
        _error = new VirtualDisplay("error", 1, 40);
        Pb.EraseScreen();
    }

    private void Note(string window, string text)
    {
        lock (Transcript) Transcript.Append('[').Append(window).Append("] ").AppendLine(text);
    }

    // ------------------------------------------------------------------
    private int ReadKeystroke(VirtualDisplay cursorDisplay)
    {
        BeforeBlockingRead?.Invoke();
        while (true)
        {
            Pb.Flush(cursorDisplay);
            int k = _term.ReadKey(IdlePollMs);
            if (k == -1)
            {
                OnIdle?.Invoke();
                continue;
            }
            if (k == 3) throw new CtrlCException();
            if (k == 23 || k == 12)      // CTRL-W / CTRL-L : repaint (ast_refresh)
            {
                Pb.FullRepaint();
                continue;
            }
            return k;
        }
    }

    private string ReadLine(string prompt, int maxLen)
    {
        _io.Erase();
        _io.SetCursorAbs(1, 1);
        _io.PutLine(prompt);
        int promptLen = prompt.Length + 1;
        int textLen = promptLen;
        var sb = new StringBuilder();
        _io.SetCursorAbs(1, textLen);
        Note("prompt", prompt);
        LastPrompt = prompt;
        while (true)
        {
            int key = ReadKeystroke(_io);
            if (key == 13 || key == 10) break;
            if (key == 127 || key == 8)
            {
                if (textLen > promptLen)
                {
                    textLen--;
                    sb.Length--;
                    _io.PutChars(" ", 1, textLen);
                    _io.SetCursorAbs(1, textLen);
                }
                continue;
            }
            if (key < 32 || key > 126) continue;
            sb.Append((char)key);
            _io.PutChars(((char)key).ToString(), 1, textLen);
            textLen++;
            _io.SetCursorAbs(1, Math.Min(textLen, _io.Cols));
            if (textLen >= maxLen) break;     // original: while keycode<>13 and text_len<40
        }
        var result = Basic.EditInput(sb.ToString());
        Note("input", result);
        return result;
    }

    /// <summary>case 1: get input (max 40 columns including the prompt) and return it.</summary>
    public string Input(string prompt)
    {
        var s = ReadLine(prompt, 40);
        if (_pendingError)
        {
            _error.Erase();
            _pendingError = false;
        }
        _scrollOk = 0;
        return s;
    }

    /// <summary>case 34: get long input (80 columns).</summary>
    public string LongInput(string prompt)
    {
        Pb.Repaste(_io, 23, 1);
        var s = ReadLine(prompt, 80);
        Pb.Repaste(_error, 23, 40);
        _scrollOk = 0;
        return s;
    }

    /// <summary>case 3: display status line and the cloak/lsj/ecm indicators.</summary>
    public void StatusLine()
    {
        string k = Basic.Space(6 - Basic.Str(DPos).Length);
        string l = Basic.Space(4 - Basic.Str(DEnergy).Length);
        string m = Basic.Space(4 - Basic.Str(DDir).Length);
        string n = Basic.Space(7 - Basic.Str(DCredits).Length);
        string p = Basic.Space(5 - Basic.Str(DFuel).Length);
        string q = Basic.Space(5 - Basic.Str(DMissiles).Length);
        string a = "Pos: " + Basic.Str(DPos) + k + " Dir: " + Basic.Str(DDir) + m +
                   " Energy: " + Basic.Str(DEnergy) + l + " Missiles: " + Basic.Str(DMissiles) + q +
                   " Fuel: " + Basic.Str(DFuel) + p + "  Credits: " + Basic.Str(DCredits) + n;
        _status.SetCursorAbs(1, 1);
        _status.PutLine(a);
        _control.SetCursorAbs(9, 12);
        _control.PutLine(Cloak == 1 ? "ON" : "OFF");
        _control.SetCursorAbs(10, 12);
        _control.PutLine(Lsj == 1 ? "ON" : "OFF");
        _control.SetCursorAbs(11, 12);
        _control.PutLine(Ecm == 1 ? "ON" : "OFF");
        Pb.Flush(_io);
    }

    /// <summary>case 4: erase trading window.</summary>
    public void EraseTrade() { _trade.Erase(); Pb.Flush(_io); }

    /// <summary>case 5/6: the menu window was never created in the original; these are no-ops.</summary>
    public void ClearMenu() { }
    public void MenuLine(string text) { }

    /// <summary>case 7</summary>
    public void EraseBig() { _big.Erase(); Pb.Flush(_io); }

    /// <summary>case 8</summary>
    public void BigLine(string text) { Note("big", text); _big.PutLine(text); Pb.Flush(_io); }

    /// <summary>case 9</summary>
    public void EraseIo() { _io.Erase(); Pb.Flush(_io); }

    /// <summary>case 10: bring up scanner + control.</summary>
    public void ShowScanner()
    {
        ScannerDisplayed = true;
        Pb.BeginUpdate();
        _scanner.Erase();
        Pb.Paste(_scanner, 3, 2);
        Pb.Paste(_control, 3, 61);
        Pb.Paste(_manual, 15, 1);
        Pb.Unpaste(_trade);
        Pb.EndUpdate(_io);
    }

    /// <summary>case 11</summary>
    public void ScannerLine(string text) { Note("scanner", text); _scanner.PutLine(text); Pb.Flush(_io); }

    /// <summary>case 12: remove scanner and control displays.</summary>
    public void HideScanner()
    {
        Pb.BeginUpdate();
        Pb.Paste(_trade, 3, 2);
        Pb.Unpaste(_scanner);
        Pb.Unpaste(_control);
        Pb.Unpaste(_manual);
        _trade.Erase();
        Pb.EndUpdate(_io);
        ScannerDisplayed = false;
    }

    /// <summary>case 13</summary>
    public void EraseScanner() { _scanner.Erase(); Pb.Flush(_io); }

    /// <summary>case 14: damage report line on the control panel.</summary>
    public void DamageReport(string text)
    {
        Note("control", text);
        _control.SetCursorAbs(4, 1);
        if (text == "ENERGY FAILING") _control.PutLine(text, Rendition.Blink);
        else if (text == "ENERGY LOW.") _control.PutLine(text, Rendition.Reverse);
        else _control.PutLine(text);
        Pb.Flush(_io);
    }

    /// <summary>case 15: landing computer state plus planet / ring / ray.</summary>
    public void LandingComputer(string text)
    {
        _control.SetCursorAbs(2, 15);
        _control.PutLine(text);
        _control.SetCursorAbs(6, 12);
        _control.PutLine(Basic.Left(PName, 7));
        _control.SetCursorAbs(7, 12);
        _control.PutLine(Basic.Str(Math.Floor(Ring)));
        _control.SetCursorAbs(8, 12);
        _control.PutLine(Basic.Str(Math.Floor(Ray)));
        Pb.Flush(_io);
    }

    /// <summary>case 16: condition (GRE/YEL/RED).</summary>
    public void Condition(string text)
    {
        Note("condition", text);
        _control.SetCursorAbs(1, 15);
        if (text == "RED") _control.PutLine(text, Rendition.Blink);
        else _control.PutLine(text);
        Pb.Flush(_io);
    }

    /// <summary>case 17: --More--, hit any key to continue.</summary>
    public void More()
    {
        _io.SetCursorAbs(2, 1);
        _io.PutLine("--More--", Rendition.Reverse);
        Note("more", "");
        LastPrompt = "--More--";
        ReadKeystroke(_io);
        _io.Erase();
        Pb.Flush(_io);
    }

    /// <summary>case 18: set up normal display.</summary>
    public void SetupNormal()
    {
        Pb.BeginUpdate();
        Pb.Paste(_text, 18, 1);
        Pb.Paste(_trade, 3, 2);
        Pb.Paste(_status, 1, 1);
        Pb.EndUpdate(_io);
    }

    /// <summary>case 19</summary>
    public void PasteBig() { Pb.Paste(_big, 2, 1); Pb.Flush(_io); }

    /// <summary>case 20</summary>
    public void UnpasteBig() { Pb.Unpaste(_big); Pb.Flush(_io); }

    /// <summary>case 21: clear text window (and manual window).</summary>
    public void EraseText() { _text.Erase(); _manual.Erase(); Pb.Flush(_io); }

    /// <summary>case 22: set up io + error window.</summary>
    public void SetupIo()
    {
        Pb.BeginUpdate();
        Pb.Paste(_io, 23, 1);
        Pb.Paste(_error, 23, 40);
        Pb.EndUpdate(_io);
    }

    /// <summary>case 23: print a line in the text window (paged through the manual window when the scanner is up).</summary>
    public void TextLine(string text)
    {
        Note("text", text);
        if (!ScannerDisplayed)
        {
            _text.PutLine(text);
        }
        else
        {
            if (_scrollOk == 7)
            {
                _scrollOk = -1;
                _io.SetCursorAbs(2, 1);
                _io.PutLine("--More--", Rendition.Reverse);
                string saved = LastPrompt;
                LastPrompt = "--More--";
                ReadKeystroke(_io);
                LastPrompt = saved;
                _io.Erase();
                _manual.Erase();
            }
            _scrollOk++;
            _manual.PutLine(text);
        }
        Pb.Flush(_io);
    }

    /// <summary>case 24</summary>
    public void TradeLine(string text) { Note("trade", text); _trade.PutLine(text); Pb.Flush(_io); }

    /// <summary>case 25</summary>
    public void IoLine(string text) { Note("io", text); _io.PutLine(text); Pb.Flush(_io); }

    /// <summary>case 26: read a single key, returned as a one character string.</summary>
    public string ReadSingleKey()
    {
        LastPrompt = "<key>";
        int k = ReadKeystroke(_io);
        var s = ((char)k).ToString();
        Note("key", s);
        return s;
    }

    /// <summary>case 27: text at RowPos/ColPos in the trade window.</summary>
    public void TradeAt(string text) { Note("trade", text); _trade.PutChars(text, RowPos, ColPos); Pb.Flush(_io); }

    /// <summary>case 28: flashing title.</summary>
    public void FlashingTitle(string text) { Note("big", text); _big.PutChars(text, 5, 28, Rendition.Bold); Pb.Flush(_io); }

    /// <summary>case 29</summary>
    public void PastePlanet() { Pb.Paste(_planet, 3, 48); Pb.Flush(_io); }

    /// <summary>case 30</summary>
    public void PlanetLine(string text) { Note("planet", text); _planet.PutLine(text); Pb.Flush(_io); }

    /// <summary>case 31</summary>
    public void UnpastePlanet() { Pb.Unpaste(_planet); Pb.Flush(_io); }

    /// <summary>case 32</summary>
    public void ErasePlanet() { _planet.Erase(); Pb.Flush(_io); }

    /// <summary>case 33: a line in the error window with a bell.</summary>
    public void Error(string text)
    {
        Note("error", text);
        Pb.RingBell();
        _error.PutLine(text);
        _pendingError = true;
        Pb.Flush(_io);
    }

    // ---- helpers used by the game for smg$begin/end_pasteboard_update ----
    public void BeginUpdate() => Pb.BeginUpdate();
    public void EndUpdate() => Pb.EndUpdate(_io);

    /// <summary>Clear the screen when the program ends (smg$delete_pasteboard).</summary>
    public void Shutdown(string farewell)
    {
        if (Pb.Muted) return;
        _term.Write("\x1b[0m\x1b[2J\x1b[H" + farewell + "\r\n");
        _term.Flush();
    }

    public string ScreenText() => Pb.ScreenText();
}
