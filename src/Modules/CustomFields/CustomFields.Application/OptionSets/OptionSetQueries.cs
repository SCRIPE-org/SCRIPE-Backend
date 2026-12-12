using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Every option set visible to the caller -- their own tenant's plus every platform-owned one, which
/// is what the ambient tenant filter already admits.
///
/// <para>
/// Deliberately NOT <c>ICacheable</c>. The mutating commands in this folder all declare
/// <c>CachePrefixesToInvalidate = ["CustomFields:"]</c>, and a cached list keyed per caller would be
/// invalidated by every unrelated custom-field write in the module while still going stale on a
/// publish that happened in another tenant's request. An uncached two-query read is cheaper than
/// being wrong about which options a field is about to be bound to.
/// </para>
/// </summary>
public sealed record GetOptionSetsQuery
    : IQuery<Result<IReadOnlyList<OptionSetResponse>>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "CustomFields.Enabled";
}

/// <summary>One set with its whole version chain.</summary>
/// <summary>
/// Represents the GetOptionSetByIdQuery type.
/// </summary>
public sealed record GetOptionSetByIdQuery(string Id)
    : IQuery<Result<OptionSetDetailResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "CustomFields.Enabled";
}

/// <summary>One version with its full item list.</summary>
/// <summary>
/// Represents the GetOptionSetVersionQuery type.
/// </summary>
public sealed record GetOptionSetVersionQuery(string Id)
    : IQuery<Result<OptionSetVersionResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "CustomFields.Enabled";
}
