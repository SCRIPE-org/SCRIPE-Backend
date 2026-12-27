namespace Core.Application.Search;

/// <summary>
/// Contact values that an owning module has already selected from its authorized candidate set.
/// Missing or unsupported fields are represented as <see langword="null"/>.
/// </summary>
/// <remarks>
/// The caller owns tenant, PBAC, FLS, field allowlist, query, persistence, candidate de-duplication,
/// and disclosure policy. Candidate values are sensitive data and must never be logged. This
/// contract contains no Contact entity, repository, identifier, or merge policy.
/// </remarks>
public sealed record ContactDuplicateCandidateInput(
    NormalizedSearchText? Name,
    NormalizedSearchEmail? Email,
    NormalizedSearchPhone? Phone
);

/// <summary>Broad, permission-safe match categories; no matched field or source value is returned.</summary>
public enum ContactDuplicateMatchKind
{
    /// <summary>An exact match on a caller-authorized normalized email or region-scoped phone.</summary>
    ExactContact = 0,

    /// <summary>An exact normalized name match.</summary>
    ExactName = 1,

    /// <summary>A safe token-boundary name prefix.</summary>
    NamePrefix = 2,

    /// <summary>All query name tokens match distinct candidate tokens exactly.</summary>
    NameToken = 3,

    /// <summary>A bounded typo-tolerant name match.</summary>
    NameFuzzy = 4,
}

/// <summary>A candidate position and coarse match score, without candidate data or a duplicate verdict.</summary>
/// <param name="CandidateIndex">Zero-based position in the caller-supplied candidate list.</param>
/// <param name="Kind">The highest-priority authorized match category.</param>
/// <param name="Score">A 0–10,000 similarity score; it is not a probability or identity decision.</param>
/// <param name="ProfileVersion">The scoring rules version used to produce this candidate signal.</param>
public readonly record struct ContactDuplicateCandidateMatch(
    int CandidateIndex,
    ContactDuplicateMatchKind Kind,
    int Score,
    int ProfileVersion
);

/// <summary>
/// Caller-owned, versioned ranking policy for a duplicate-candidate request. Weights affect only
/// ordering; the returned match score remains the underlying match score. Fuzzy thresholds may be
/// raised from the shared conservative minimum, never lowered.
/// The owning module must keep a version stable for identical policy values and increment it when
/// changing any weight or the fuzzy threshold; this policy must not be selected from untrusted input.
/// </summary>
public sealed record ContactDuplicateCandidateScoringPolicy(
    int Version,
    int ExactContactWeight,
    int ExactNameWeight,
    int NamePrefixWeight,
    int NameTokenWeight,
    int NameFuzzyWeight,
    int MinimumFuzzyScore
)
{
    /// <summary>The highest accepted rank weight; weights control ordering only.</summary>
    public const int MaximumRankWeight = 10_000;

    /// <summary>The shared default policy, which preserves the original match-category order.</summary>
    public static ContactDuplicateCandidateScoringPolicy Default { get; } =
        new(
            Version: ContactDuplicateCandidateScorer.CurrentProfileVersion,
            ExactContactWeight: 500,
            ExactNameWeight: 400,
            NamePrefixWeight: 300,
            NameTokenWeight: 200,
            NameFuzzyWeight: 100,
            MinimumFuzzyScore: MultilingualSearchMatcher.MinimumAcceptedScore
        );

    internal bool IsValid =>
        Version > 0
        && IsSupportedWeight(ExactContactWeight)
        && IsSupportedWeight(ExactNameWeight)
        && IsSupportedWeight(NamePrefixWeight)
        && IsSupportedWeight(NameTokenWeight)
        && IsSupportedWeight(NameFuzzyWeight)
        && MinimumFuzzyScore is >= MultilingualSearchMatcher.MinimumAcceptedScore and <= 10_000;

    internal int WeightFor(ContactDuplicateMatchKind kind) =>
        kind switch
        {
            ContactDuplicateMatchKind.ExactContact => ExactContactWeight,
            ContactDuplicateMatchKind.ExactName => ExactNameWeight,
            ContactDuplicateMatchKind.NamePrefix => NamePrefixWeight,
            ContactDuplicateMatchKind.NameToken => NameTokenWeight,
            ContactDuplicateMatchKind.NameFuzzy => NameFuzzyWeight,
            _ => int.MinValue,
        };

    private static bool IsSupportedWeight(int weight) => weight is >= 0 and <= MaximumRankWeight;
}

/// <summary>
/// Scores a bounded list of candidates that an owning module has already selected and authorized.
/// The method performs no database access, authorization, identity decision, or merge operation.
/// </summary>
public static class ContactDuplicateCandidateScorer
{
    /// <summary>Version of the duplicate candidate ranking and score interpretation rules.</summary>
    public const int CurrentProfileVersion = 1;

    /// <summary>Maximum caller-authorized candidates scored by one invocation.</summary>
    public const int MaximumCandidateCount = 200;

    /// <summary>Default maximum number of ranked candidate signals returned.</summary>
    public const int DefaultMaximumResultCount = 20;

    /// <summary>Hard upper bound for one result page.</summary>
    public const int MaximumResultCount = 50;

    /// <summary>
    /// Ranks exact authorized contact matches before name matches, then exact, prefix, token and
    /// bounded fuzzy name classes. One result is emitted per input position and ties are stable.
    /// Invalid or stale query profiles fail closed; invalid candidate fields are ignored.
    /// </summary>
    /// <param name="queryName">A current-profile name normalized by <see cref="MultilingualSearchNormalizer"/>.</param>
    /// <param name="queryEmail">An exact email key normalized by <see cref="ContactSearchNormalizer"/>.</param>
    /// <param name="queryPhone">An exact explicit-region phone key; unresolved phones cannot be searched.</param>
    /// <param name="candidates">Unique, already authorized candidates in deterministic caller order.</param>
    /// <param name="matches">Ranked candidate positions and coarse match signals, or an empty list on invalid input.</param>
    /// <param name="maximumResults">A bounded result count from 1 through <see cref="MaximumResultCount"/>.</param>
    /// <returns><see langword="true"/> if the bounded request was valid, including a valid no-match result.</returns>
    public static bool TryScore(
        NormalizedSearchText? queryName,
        NormalizedSearchEmail? queryEmail,
        NormalizedSearchPhone? queryPhone,
        IReadOnlyList<ContactDuplicateCandidateInput>? candidates,
        out IReadOnlyList<ContactDuplicateCandidateMatch> matches,
        int maximumResults = DefaultMaximumResultCount,
        ContactDuplicateCandidateScoringPolicy? scoringPolicy = null
    )
    {
        matches = Array.Empty<ContactDuplicateCandidateMatch>();
        var policy = scoringPolicy ?? ContactDuplicateCandidateScoringPolicy.Default;
        if (
            candidates is null
            || candidates.Count > MaximumCandidateCount
            || maximumResults is < 1 or > MaximumResultCount
            || !policy.IsValid
            || queryName is null && queryEmail is null && queryPhone is null
            || queryName is not null && !IsSupportedName(queryName)
            || queryEmail is { } emailQuery && !IsSupportedEmail(emailQuery)
            || queryPhone is { } phoneQuery && !IsSupportedPhone(phoneQuery)
        )
        {
            return false;
        }

        var ranked = new List<ContactDuplicateCandidateMatch>(
            Math.Min(candidates.Count, maximumResults)
        );
        for (var index = 0; index < candidates.Count; index++)
        {
            var candidate = candidates[index];
            if (candidate is null)
            {
                return false;
            }

            ContactDuplicateCandidateMatch? best = null;

            if (
                queryEmail is { } queryEmailValue
                && candidate.Email is { } candidateEmail
                && IsSupportedEmail(candidateEmail)
                && string.Equals(
                    queryEmailValue.SearchKey,
                    candidateEmail.SearchKey,
                    StringComparison.Ordinal
                )
            )
            {
                best = new ContactDuplicateCandidateMatch(
                    index,
                    ContactDuplicateMatchKind.ExactContact,
                    10_000,
                    policy.Version
                );
            }

            if (
                queryPhone is { } queryPhoneValue
                && candidate.Phone is { } candidatePhone
                && IsSupportedPhone(candidatePhone)
                && string.Equals(
                    queryPhoneValue.SearchKey,
                    candidatePhone.SearchKey,
                    StringComparison.Ordinal
                )
            )
            {
                best = Prefer(
                    best,
                    new ContactDuplicateCandidateMatch(
                        index,
                        ContactDuplicateMatchKind.ExactContact,
                        10_000,
                        policy.Version
                    ),
                    policy
                );
            }

            if (
                queryName is not null
                && candidate.Name is not null
                && IsSupportedName(candidate.Name)
                && MultilingualSearchMatcher.TryMatch(queryName, candidate.Name, out var nameMatch)
            )
            {
                var kind = nameMatch.Kind switch
                {
                    MultilingualSearchMatchKind.Exact => ContactDuplicateMatchKind.ExactName,
                    MultilingualSearchMatchKind.Prefix => ContactDuplicateMatchKind.NamePrefix,
                    MultilingualSearchMatchKind.Token => ContactDuplicateMatchKind.NameToken,
                    MultilingualSearchMatchKind.Fuzzy => ContactDuplicateMatchKind.NameFuzzy,
                    _ => (ContactDuplicateMatchKind?)null,
                };

                if (
                    kind is { } matchKind
                    && (
                        matchKind != ContactDuplicateMatchKind.NameFuzzy
                        || nameMatch.Score >= policy.MinimumFuzzyScore
                    )
                )
                {
                    best = Prefer(
                        best,
                        new ContactDuplicateCandidateMatch(
                            index,
                            matchKind,
                            nameMatch.Score,
                            policy.Version
                        ),
                        policy
                    );
                }
            }

            if (best is { } candidateMatch)
            {
                ranked.Add(candidateMatch);
            }
        }

        matches = ranked
            .OrderByDescending(match => policy.WeightFor(match.Kind))
            .ThenBy(match => match.Kind)
            .ThenByDescending(match => match.Score)
            .ThenBy(match => match.CandidateIndex)
            .Take(maximumResults)
            .ToArray();
        return true;
    }

    private static ContactDuplicateCandidateMatch Prefer(
        ContactDuplicateCandidateMatch? current,
        ContactDuplicateCandidateMatch proposed,
        ContactDuplicateCandidateScoringPolicy policy
    ) =>
        current is null
        || policy.WeightFor(proposed.Kind) > policy.WeightFor(current.Value.Kind)
        || policy.WeightFor(proposed.Kind) == policy.WeightFor(current.Value.Kind)
            && (
                (int)proposed.Kind < (int)current.Value.Kind
                || proposed.Kind == current.Value.Kind && proposed.Score > current.Value.Score
            )
            ? proposed
            : current.Value;

    private static bool IsSupportedName(NormalizedSearchText value)
    {
        if (
            value.ProfileVersion != MultilingualSearchNormalizer.CurrentProfileVersion
            || string.IsNullOrEmpty(value.Value)
            || value.Tokens is null
            || value.Tokens.Count == 0
            || !MultilingualSearchNormalizer.TryNormalize(value.Value, out var normalized)
        )
        {
            return false;
        }

        return string.Equals(normalized.Value, value.Value, StringComparison.Ordinal)
            && normalized.Tokens.SequenceEqual(value.Tokens, StringComparer.Ordinal);
    }

    private static bool IsSupportedEmail(NormalizedSearchEmail value)
    {
        if (
            value.ProfileVersion != ContactSearchNormalizer.CurrentEmailProfileVersion
            || string.IsNullOrEmpty(value.SearchKey)
            || !ContactSearchNormalizer.TryNormalizeEmail(value.SearchKey, out var normalized)
        )
        {
            return false;
        }

        return string.Equals(normalized.SearchKey, value.SearchKey, StringComparison.Ordinal);
    }

    private static bool IsSupportedPhone(NormalizedSearchPhone value)
    {
        if (
            value.ProfileVersion != ContactSearchNormalizer.CurrentPhoneProfileVersion
            || value.Status != PhoneSearchNormalizationStatus.RegionScopedDigits
            || value.E164 is not null
            || string.IsNullOrEmpty(value.RegionCode)
            || value.RegionCode.Length != 2
            || !char.IsAsciiLetter(value.RegionCode[0])
            || !char.IsAsciiLetter(value.RegionCode[1])
            || string.IsNullOrEmpty(value.SearchKey)
        )
        {
            return false;
        }

        string region;
        try
        {
            region = new System.Globalization.RegionInfo(
                value.RegionCode
            ).TwoLetterISORegionName.ToUpperInvariant();
        }
        catch (ArgumentException)
        {
            return false;
        }

        if (
            !string.Equals(region, value.RegionCode, StringComparison.Ordinal)
            || !value.SearchKey.StartsWith(region + ":", StringComparison.Ordinal)
        )
        {
            return false;
        }

        var digits = value.SearchKey.AsSpan(region.Length + 1);
        if (!digits.IsEmpty && digits[0] == '+')
        {
            digits = digits[1..];
        }

        return digits.Length is > 0 and <= ContactSearchNormalizer.MaximumPhoneDigits
            && digits.IndexOfAnyExceptInRange('0', '9') < 0;
    }
}
