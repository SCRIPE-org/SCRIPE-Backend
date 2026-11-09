using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Hrms.Application.Commands;

/// <summary>
/// Create a new certification
/// </summary>
public sealed record CreateCertificationCommand(
    string StaffMemberId,
    string Name,
    string? Issuer,
    DateTime IssuedOn,
    DateTime? ExpiresOn
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Certifications:"];
}

/// <summary>
/// Update an existing certification
/// </summary>
public sealed record UpdateCertificationCommand(
    string Id,
    string StaffMemberId,
    string Name,
    string? Issuer,
    DateTime IssuedOn,
    DateTime? ExpiresOn
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Certifications:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "certifications" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from the certifications controller.
    /// Known limitation: <see cref="Issuer"/> and <see cref="ExpiresOn"/> are nullable and
    /// assigned unconditionally by <c>UpdateCertificationCommandHandler</c> (no <c>!= null</c>
    /// guard), so a restricted caller can still send <c>null</c> to silently clear either field.
    /// Accepted product-wide trade-off, same as <c>UpdateAdminCommandHandler</c>'s own
    /// patch-safe fields.
    /// </summary>
    public string RestrictableResource => "certifications";
}

/// <summary>
/// Delete a certification (soft delete)
/// </summary>
public sealed record DeleteCertificationCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Certifications:"];
}
