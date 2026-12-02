namespace Core.Application.Search;

/// <summary>
/// A bounded, versioned search-text value. It is suitable for name-like search only; it must not be
/// used for identity equality, phone/email normalization, legal identifiers, or automatic merging.
/// </summary>
public sealed record NormalizedSearchText(
    int ProfileVersion,
    string Value,
    IReadOnlyList<string> Tokens
);
