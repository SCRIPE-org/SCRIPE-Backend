using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.SignupContent.UpdateSignupWelcomeContent;

/// <summary>
/// Upserts the "default" welcome content row.
/// All fields are required (no partial update) to keep the screen consistent.
/// </summary>
/// <remarks>
/// No live FLS restriction candidate today (marketing copy singleton, "no partial update" by
/// design) -- wired for consistency with the other two "signupcontent" commands.
/// <see cref="HeadlineEn"/> is used as the test stand-in property.
/// </remarks>
/// <summary>
/// Represents the UpdateSignupWelcomeContentCommand type.
/// </summary>
public sealed record UpdateSignupWelcomeContentCommand(
    string HeadlineEn,
    string HeadlineAr,
    string SubcopyEn,
    string SubcopyAr,
    string CtaLabelEn,
    string CtaLabelAr,
    int TrustedByCount,
    string TrustedByLabelEn,
    string TrustedByLabelAr
) : ICommand, IInvalidatesCache, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["SignupWelcomeContent:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "signupcontent" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>SignupContentController</c>
    /// (lowercased controller name minus the "Controller" suffix; no explicit
    /// <c>[Resource]</c> attribute). Shared with <c>UpdateSignupCustomerLogoCommand</c> and
    /// <c>UpdateSignupTrustMarkCommand</c>.
    /// </summary>
    public string RestrictableResource => "signupcontent";
}
