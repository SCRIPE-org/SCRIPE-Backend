using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Hrms.Application.Commands;

/// <summary>
/// Create a new qualification
/// </summary>
public sealed record CreateQualificationCommand(
    string StaffMemberId,
    string Title,
    string? Institution,
    DateTime? AwardedOn
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Qualifications:"];
}

/// <summary>
/// Update an existing qualification
/// </summary>
public sealed record UpdateQualificationCommand(
    string Id,
    string StaffMemberId,
    string Title,
    string? Institution,
    DateTime? AwardedOn
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Qualifications:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "qualifications" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from the qualifications controller.
    /// Known limitation: <see cref="Institution"/> and <see cref="AwardedOn"/> are nullable
    /// and assigned unconditionally by <c>UpdateQualificationCommandHandler</c> (no
    /// <c>!= null</c> guard), so a restricted caller can still send <c>null</c> to silently
    /// clear either field. Accepted product-wide trade-off, same as
    /// <c>UpdateAdminCommandHandler</c>'s own patch-safe fields.
    /// </summary>
    public string RestrictableResource => "qualifications";
}

/// <summary>
/// Delete a qualification (soft delete)
/// </summary>
public sealed record DeleteQualificationCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Hrms.Enabled";
    public string[] CachePrefixesToInvalidate => ["Qualifications:"];
}
