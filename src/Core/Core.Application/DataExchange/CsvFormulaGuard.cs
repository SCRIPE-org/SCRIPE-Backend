using System.Globalization;
using System.Text;

namespace Core.Application.DataExchange;

/// <summary>
/// Neutralizes spreadsheet formula injection (OWASP CSV / Excel Injection) and BiDi spoofing characters.
/// </summary>
public static class CsvFormulaGuard
{
    private static readonly char[] FormulaTriggerChars = ['=', '+', '-', '@', '\t', '\r', '\n'];

    /// <summary>
    /// Prefixes values starting with formula trigger characters (including after leading whitespace or Unicode Format invisibles)
    /// with a single apostrophe so Excel, LibreOffice, and Google Sheets treat them strictly as text.
    /// </summary>
    public static string Neutralize(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];
            if (Array.IndexOf(FormulaTriggerChars, ch) >= 0)
                return "'" + value;

            if (
                char.IsWhiteSpace(ch)
                || CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.Format
            )
                continue;

            break;
        }

        return value;
    }

    /// <summary>
    /// Removes dangerous Unicode bidirectional override/isolate control characters (U+200E..U+202E, U+2066..U+2069)
    /// when sanitizing inbound spreadsheet text while preserving Arabic presentation characters.
    /// </summary>
    public static string StripBidiControls(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        StringBuilder? sb = null;
        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];
            if (IsBidiControl(ch))
            {
                if (sb is null)
                {
                    sb = new StringBuilder(value.Length);
                    if (i > 0)
                        sb.Append(value, 0, i);
                }
            }
            else if (sb is not null)
            {
                sb.Append(ch);
            }
        }

        return sb?.ToString() ?? value;
    }

    private static bool IsBidiControl(char ch) =>
        ch
            is '\u200E'
                or '\u200F'
                or (>= '\u202A' and <= '\u202E')
                or (>= '\u2066' and <= '\u2069');
}
