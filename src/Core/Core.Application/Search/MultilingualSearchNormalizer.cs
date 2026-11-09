using System.Globalization;
using System.Text;

namespace Core.Application.Search;

/// <summary>
/// Deterministic name-search normalization shared by module-owned search adapters. Profiles 1 and 2
/// preserve their historical canonical-decomposition behavior. Profile 3 removes Arabic harakat and
/// Latin combining accents while preserving combining marks used by other writing systems. All
/// profiles fold common Alef variants and Arabic-Indic digits; profile 1 alone folds ya-maqsura to
/// ya. Every profile preserves ta-marbuta and must not alter phone, email, or legal-ID values.
/// </summary>
public static class MultilingualSearchNormalizer
{
    public const int LegacyProfileVersion = 1;
    public const int PreviousProfileVersion = 2;
    public const int CurrentProfileVersion = 3;
    public const int MaximumInputLength = 256;
    public const int MaximumTokenCount = 16;

    /// <summary>
    /// Normalizes bounded name-like search text. Returns false for unsupported profiles or values
    /// outside the input, normalized-output, or token budgets; empty and punctuation-only queries are valid empty searches.
    /// </summary>
    public static bool TryNormalize(
        string? input,
        out NormalizedSearchText normalized,
        int profileVersion = CurrentProfileVersion
    )
    {
        normalized = new NormalizedSearchText(profileVersion, string.Empty, Array.Empty<string>());
        if (
            profileVersion
                is not (LegacyProfileVersion or PreviousProfileVersion or CurrentProfileVersion)
            || input is { Length: > MaximumInputLength }
        )
        {
            return false;
        }

        string decomposed;
        try
        {
            decomposed = (input ?? string.Empty).Normalize(NormalizationForm.FormD);
        }
        catch (ArgumentException)
        {
            // .NET strings can contain unpaired UTF-16 surrogates even though valid JSON text cannot.
            // A public search boundary should fail closed rather than throw on malformed input.
            return false;
        }

        var normalizedRunes = new StringBuilder(decomposed.Length);
        var previousBaseWasLatin = false;
        foreach (var rune in decomposed.EnumerateRunes())
        {
            var category = Rune.GetUnicodeCategory(rune);
            var isCombiningMark = IsCombiningMark(category);
            if (
                rune.Value == 0x0640
                || IsArabicHarakat(rune.Value)
                || (profileVersion != CurrentProfileVersion && isCombiningMark)
                || (
                    profileVersion == CurrentProfileVersion
                    && isCombiningMark
                    && previousBaseWasLatin
                )
            )
            {
                continue;
            }

            var folded = FoldRune(rune, profileVersion);
            var normalizedRune = Rune.ToLowerInvariant(folded).ToString();
            if (normalizedRunes.Length > MaximumInputLength - normalizedRune.Length)
            {
                return false;
            }

            normalizedRunes.Append(normalizedRune);
            if (!isCombiningMark)
            {
                previousBaseWasLatin = IsLatinLetter(rune);
            }
        }

        var tokens = new List<string>();
        var token = new StringBuilder();
        foreach (var rune in normalizedRunes.ToString().EnumerateRunes())
        {
            var category = Rune.GetUnicodeCategory(rune);
            if (Rune.IsLetterOrDigit(rune) || IsCombiningMark(category) && token.Length > 0)
            {
                token.Append(rune.ToString());
                continue;
            }

            AddToken(tokens, token);
            if (tokens.Count > MaximumTokenCount)
            {
                return false;
            }
        }

        AddToken(tokens, token);
        if (tokens.Count > MaximumTokenCount)
        {
            return false;
        }

        normalized = new NormalizedSearchText(profileVersion, string.Join(' ', tokens), tokens);
        return true;
    }

    private static Rune FoldRune(Rune rune, int profileVersion) =>
        rune.Value switch
        {
            0x0622 or 0x0623 or 0x0625 or 0x0671 => new Rune(0x0627), // Alef variants -> Alef
            0x0649 when profileVersion == LegacyProfileVersion => new Rune(0x064A), // Preserve v1 stored-key semantics.
            >= 0x0660 and <= 0x0669 => new Rune('0' + rune.Value - 0x0660),
            >= 0x06F0 and <= 0x06F9 => new Rune('0' + rune.Value - 0x06F0),
            _ => rune,
        };

    private static bool IsCombiningMark(UnicodeCategory category) =>
        category
            is UnicodeCategory.NonSpacingMark
                or UnicodeCategory.SpacingCombiningMark
                or UnicodeCategory.EnclosingMark;

    private static bool IsArabicHarakat(int value) => value is >= 0x064B and <= 0x065F or 0x0670;

    private static bool IsLatinLetter(Rune rune) =>
        Rune.IsLetter(rune)
        && (
            rune.Value
            is >= 0x0041
                and <= 0x024F
                or >= 0x1E00
                and <= 0x1EFF
                or >= 0x2C60
                and <= 0x2C7F
                or >= 0xA720
                and <= 0xA7FF
                or >= 0xAB30
                and <= 0xAB6F
                or >= 0x10780
                and <= 0x107BF
                or >= 0x1DF00
                and <= 0x1DFFF
        );

    private static void AddToken(List<string> tokens, StringBuilder token)
    {
        if (token.Length == 0)
        {
            return;
        }

        tokens.Add(token.ToString());
        token.Clear();
    }
}
