using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.SignupContent.UpdateSignupTrustMark;

/// <summary>Updates an existing trust mark.</summary>
public sealed record UpdateSignupTrustMarkCommand(
    string Id,
    string Kind,
    string LabelEn,
    string LabelAr,
    string? IconKey,
    string? AssetUrl,
    bool IsRealData
) : ICommand, IInvalidatesCache
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["SignupTrustMark:"];
}
