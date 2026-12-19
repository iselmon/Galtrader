using System.Globalization;

namespace Galtrader.Core;

/// <summary>
/// Helpers that emulate the VAX BASIC intrinsic functions used by the original
/// program (STR$, VAL, INT, SPACE$, EDIT$ ...) so the ported logic reads close
/// to the source.
/// </summary>
public static class Basic
{
    /// <summary>VAX BASIC STR$: numeric to string, no leading blank.</summary>
    public static string Str(double v)
    {
        if (double.IsNaN(v) || double.IsInfinity(v)) return "0";
        if (Math.Abs(v - Math.Round(v)) < 1e-9 && Math.Abs(v) < 1e15)
            return ((long)Math.Round(v)).ToString(CultureInfo.InvariantCulture);
        return v.ToString("0.####", CultureInfo.InvariantCulture);
    }

    public static string Str(int v) => v.ToString(CultureInfo.InvariantCulture);

    /// <summary>VAX BASIC INT: floor.</summary>
    public static double Int(double v) => Math.Floor(v);

    /// <summary>
    /// VAX BASIC VAL. Returns false when the text is not numeric (the original
    /// raised error 52 which the global handler turned into "Numeric input expected").
    /// </summary>
    public static bool TryVal(string s, out double v)
    {
        v = 0;
        if (s == null) return true;
        s = s.Trim();
        if (s.Length == 0) return true;
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
    }

    public static string Space(double n) => n <= 0 ? "" : new string(' ', (int)n);

    public static string Left(string s, int n)
    {
        if (n <= 0 || s == null) return "";
        return s.Length <= n ? s : s.Substring(0, n);
    }

    public static string Right(string s, int n)
    {
        if (n <= 0 || s == null) return "";
        return s.Length <= n ? s : s.Substring(s.Length - n);
    }

    /// <summary>MID$(s, start, len) with 1-based start.</summary>
    public static string Mid(string s, int start, int len)
    {
        if (s == null || len <= 0 || start < 1 || start > s.Length) return "";
        if (start - 1 + len > s.Length) len = s.Length - (start - 1);
        return s.Substring(start - 1, len);
    }

    /// <summary>Fixed-width BASIC string field: pad or truncate to width.</summary>
    public static string Fixed(string s, int width)
    {
        s ??= "";
        if (s.Length >= width) return s.Substring(0, width);
        return s.PadRight(width);
    }

    /// <summary>EDIT$(s,152): trim leading/trailing blanks, collapse runs of blanks.</summary>
    public static string EditInput(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var parts = s.Replace('\t', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', parts);
    }

    /// <summary>EDIT$(s,128): remove trailing blanks.</summary>
    public static string TrimEnd(string s) => (s ?? "").TrimEnd(' ', '\t');

    /// <summary>EDIT$(s,32): upper case.</summary>
    public static string Upper(string s) => (s ?? "").ToUpperInvariant();

    /// <summary>BASIC string equality pads the shorter operand with blanks.</summary>
    public static bool StrEq(string a, string b) => TrimEnd(a) == TrimEnd(b);

    public static int Sgn(double v) => v > 0 ? 1 : v < 0 ? -1 : 0;

    public static string TimeOfDay() => DateTime.Now.ToString("hh:mm tt", CultureInfo.InvariantCulture);
}
