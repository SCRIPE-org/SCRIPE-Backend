using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Create a new legalEntity
/// </summary>
public sealed record CreateLegalEntityCommand(
    string Name,
    string? RegistrationNumber,
    string Country,
    string? DefaultTimeZone
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["LegalEntities:"];
}

/// <summary>
/// Update an existing legalEntity
/// </summary>
public sealed record UpdateLegalEntityCommand(
    string Id,
    string Name,
    string? RegistrationNumber,
    string Country,
    string? DefaultTimeZone
) : ICommand, IInvalidatesCache, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["LegalEntities:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "legal-entities" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>LegalEntitiesController</c>.
    /// Guards <c>Name</c> and <c>RegistrationNumber</c>. <see cref="DefaultTimeZone"/> is
    /// locale/config, not a restrictable business field, so it is intentionally out of scope
    /// here.
    /// Known limitation: <see cref="RegistrationNumber"/> is nullable and assigned
    /// unconditionally by <c>UpdateLegalEntityCommandHandler</c> (no <c>!= null</c> guard), so
    /// a caller restricted from RegistrationNumber can still send <c>null</c> to silently clear
    /// it -- the same patch-safety trade-off <c>UpdateAdminCommand</c> documents for its own
    /// restricted fields.
    /// </summary>
    public string RestrictableResource => "legal-entities";
}

/// <summary>
/// Delete a legalEntity (soft delete)
/// </summary>
public sealed record DeleteLegalEntityCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string[] CachePrefixesToInvalidate => ["LegalEntities:"];
}
