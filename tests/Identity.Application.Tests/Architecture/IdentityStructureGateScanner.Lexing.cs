using System;
using System.Text;
using System.Text.RegularExpressions;

namespace Identity.Application.Tests.Architecture;

/// <summary>
/// Source lexing and structural declaration helper routines for <see cref="IdentityStructureGateScanner"/>.
/// </summary>
internal static partial class IdentityStructureGateScanner
{
    /// <summary>
    /// Strips C# comments and string/character literals while preserving line breaks for deterministic structural analysis.
    /// </summary>
    /// <param name="source">Raw C# source text.</param>
    /// <returns>Source text with comments and literal contents blanked.</returns>
    public static string StripCommentsAndLiterals(string source)
    {
        var sb = new StringBuilder(source.Length);
        var i = 0;
        while (i < source.Length)
        {
            var c = source[i];
            var next = i + 1 < source.Length ? source[i + 1] : '\0';

            if (c == '/' && next == '/')
            {
                i = SkipToLineEnd(source, sb, i);
            }
            else if (c == '/' && next == '*')
            {
                i = SkipBlockComment(source, sb, i);
            }
            else if (c == '@' && next == '"')
            {
                i = SkipVerbatimString(source, sb, i + 2);
            }
            else if (c == '"')
            {
                i = IsTripleQuote(source, i)
                    ? SkipRawString(source, sb, i)
                    : SkipQuotedLiteral(source, sb, i + 1, '"');
            }
            else if (c == '\'')
            {
                i = SkipQuotedLiteral(source, sb, i + 1, '\'');
            }
            else
            {
                sb.Append(c);
                i++;
            }
        }

        return sb.ToString();
    }

    private static bool LooksLikeTypeKeywordAtStart(ReadOnlySpan<char> span, out int keywordLength)
    {
        ReadOnlySpan<string> keywords =
        [
            "class",
            "record",
            "struct",
            "interface",
            "enum",
            "delegate",
        ];
        foreach (var kw in keywords)
        {
            if (
                span.StartsWith(kw, StringComparison.Ordinal)
                && span.Length > kw.Length
                && char.IsWhiteSpace(span[kw.Length])
            )
            {
                keywordLength = kw.Length;
                return true;
            }
        }

        keywordLength = 0;
        return false;
    }

    private static string? ExtractSecondGenericArgument(string code, int startAfterLt)
    {
        var depth = 1;
        var commaIndex = -1;
        for (var i = startAfterLt; i < code.Length; i++)
        {
            var c = code[i];
            if (c == '<')
            {
                depth++;
            }
            else if (c == '>')
            {
                depth--;
                if (depth == 0)
                {
                    if (commaIndex < 0)
                    {
                        return null;
                    }

                    return MyRegex()
                        .Replace(code.Substring(commaIndex + 1, i - commaIndex - 1), string.Empty);
                }
            }
            else if (c == ',' && depth == 1 && commaIndex < 0)
            {
                commaIndex = i;
            }
        }

        return null;
    }

    private static int SkipToLineEnd(string s, StringBuilder sb, int i)
    {
        while (i < s.Length && s[i] != '\n')
        {
            i++;
        }

        if (i < s.Length)
        {
            sb.Append('\n');
            i++;
        }

        return i;
    }

    private static int SkipBlockComment(string s, StringBuilder sb, int i)
    {
        i += 2;
        while (i + 1 < s.Length && !(s[i] == '*' && s[i + 1] == '/'))
        {
            if (s[i] == '\n')
            {
                sb.Append('\n');
            }

            i++;
        }

        return Math.Min(s.Length, i + 2);
    }

    private static int SkipVerbatimString(string s, StringBuilder sb, int i)
    {
        sb.Append("\"\"");
        while (i < s.Length)
        {
            if (s[i] == '\n')
            {
                sb.Append('\n');
            }

            if (s[i] == '"')
            {
                if (i + 1 < s.Length && s[i + 1] == '"')
                {
                    i += 2;
                    continue;
                }

                return i + 1;
            }

            i++;
        }

        return s.Length;
    }

    private static int SkipQuotedLiteral(string s, StringBuilder sb, int i, char quote)
    {
        sb.Append(quote).Append(quote);
        while (i < s.Length)
        {
            if (s[i] == '\\')
            {
                i += 2;
                continue;
            }

            if (s[i] == '\n')
            {
                sb.Append('\n');
            }

            if (s[i] == quote)
            {
                return i + 1;
            }

            i++;
        }

        return s.Length;
    }

    private static bool IsTripleQuote(string s, int i) =>
        i + 2 < s.Length && s[i] == '"' && s[i + 1] == '"' && s[i + 2] == '"';

    private static int SkipRawString(string s, StringBuilder sb, int i)
    {
        var quoteCount = 0;
        while (i < s.Length && s[i] == '"')
        {
            quoteCount++;
            i++;
        }

        sb.Append("\"\"");
        while (i < s.Length)
        {
            if (s[i] == '\n')
            {
                sb.Append('\n');
            }

            if (s[i] == '"')
            {
                var run = 0;
                while (i + run < s.Length && s[i + run] == '"')
                {
                    run++;
                }

                if (run >= quoteCount)
                {
                    return i + quoteCount;
                }

                i += run;
                continue;
            }

            i++;
        }

        return s.Length;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex MyRegex();
}
