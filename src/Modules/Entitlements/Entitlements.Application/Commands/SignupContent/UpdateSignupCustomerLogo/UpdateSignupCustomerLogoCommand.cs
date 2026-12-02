using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.SignupContent.UpdateSignupCustomerLogo;

/// <summary>Updates an existing customer logo.</summary>
/// <remarks>Candidate for FLS restriction: <see cref="Name"/>.</remarks>
/// <summary>
/// Represents the UpdateSignupCustomerLogoCommand type.
/// </summary>
public sealed record UpdateSignupCustomerLogoCommand(
    string Id,
    string Name,
    string AssetUrl,
    bool IsRealData
) : ICommand, IInvalidatesCache, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["SignupCustomerLogo:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "signupcontent" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>SignupContentController</c>
    /// (lowercased controller name minus the "Controller" suffix; no explicit
    /// <c>[Resource]</c> attribute). Shared with <c>UpdateSignupTrustMarkCommand</c> and
    /// <c>UpdateSignupWelcomeContentCommand</c>.
    /// </summary>
    public string RestrictableResource => "signupcontent";
}
