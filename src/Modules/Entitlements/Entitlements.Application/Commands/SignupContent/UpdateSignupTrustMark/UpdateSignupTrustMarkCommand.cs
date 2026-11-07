using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.SignupContent.UpdateSignupTrustMark;

/// <summary>Updates an existing trust mark.</summary>
/// <remarks>Candidates for FLS restriction: <see cref="LabelEn"/>, <see cref="LabelAr"/>.</remarks>
/// <summary>
/// Represents the UpdateSignupTrustMarkCommand type.
/// </summary>
public sealed record UpdateSignupTrustMarkCommand(
    string Id,
    string Kind,
    string LabelEn,
    string LabelAr,
    string? IconKey,
    string? AssetUrl,
    bool IsRealData
) : ICommand, IInvalidatesCache, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["SignupTrustMark:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "signupcontent" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>SignupContentController</c>
    /// (lowercased controller name minus the "Controller" suffix; no explicit
    /// <c>[Resource]</c> attribute). Shared with <c>UpdateSignupCustomerLogoCommand</c> and
    /// <c>UpdateSignupWelcomeContentCommand</c>.
    /// </summary>
    public string RestrictableResource => "signupcontent";
}
