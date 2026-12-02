using CustomFields.Domain.Enums;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// One shared option set, as an admin list row.
/// </summary>
/// <param name="Id">Encrypted external id, same convention as every other DTO in this module.</param>
/// <param name="IsPlatformOwned">
/// Derived from <c>TenantId == null</c>, never from a stored ownership column. There is no ownership
/// enum by design: every tenant guard in this module reads <c>TenantId</c>, and a second stored copy
/// of the same fact would be a source of truth those guards could disagree with.
/// </param>
/// <param name="IsSystemManaged">
/// True for a set the platform's own code maintains. Not editable through this API by anyone,
/// including a Super Admin -- the one fact <c>TenantId</c> cannot express.
/// </param>
/// <param name="PublishedVersionId">
/// The single Published version, or null when the set has none yet. Null is a normal, usable state:
/// a set with only Draft versions exists and simply cannot be bound to.
/// </param>
/// <summary>
/// Represents the OptionSetResponse type.
/// </summary>
public sealed record OptionSetResponse(
    string Id,
    string StableKey,
    string LabelEn,
    string? LabelAr,
    string? Description,
    bool IsSystemManaged,
    bool IsPlatformOwned,
    int VersionCount,
    string? PublishedVersionId,
    int? PublishedVersionNumber
);

/// <summary>One version of a set, without its items -- the shape a detail screen lists.</summary>
/// <summary>
/// Represents the OptionSetVersionSummaryResponse type.
/// </summary>
public sealed record OptionSetVersionSummaryResponse(
    string Id,
    int VersionNumber,
    FieldVersionStatus Status,
    DateTime? PublishedAtUtc,
    int ItemCount
);

/// <summary>A set together with its whole version chain.</summary>
/// <summary>
/// Represents the OptionSetDetailResponse type.
/// </summary>
public sealed record OptionSetDetailResponse(
    OptionSetResponse Set,
    IReadOnlyList<OptionSetVersionSummaryResponse> Versions
);

/// <summary>One item of a version.</summary>
/// <summary>
/// Represents the OptionSetItemResponse type.
/// </summary>
public sealed record OptionSetItemResponse(
    string Id,
    string Key,
    string LabelEn,
    string? LabelAr,
    string? Color,
    string? IconKey,
    int SortOrder,
    FieldOptionStatus Status
);

/// <summary>One version of a set with its full item list -- what a bind decision is made against.</summary>
/// <summary>
/// Represents the OptionSetVersionResponse type.
/// </summary>
public sealed record OptionSetVersionResponse(
    string Id,
    string OptionSetId,
    int VersionNumber,
    FieldVersionStatus Status,
    DateTime? PublishedAtUtc,
    IReadOnlyList<OptionSetItemResponse> Items
);
