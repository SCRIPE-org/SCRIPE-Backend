using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Contacts.Application.Commands;

/// <summary>
/// Create a new organizationProfile
/// </summary>
public sealed record CreatePartyOrganizationCommand(Guid ContactId, string LegalName, string? TaxId)
    : ICommand<Guid>,
        IInvalidatesCache,
        IRequireFeature,
        IBlanketRestrictedWrite,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["OrganizationProfiles:"];
    public string RestrictableResource => "organization-profiles";
}

/// <summary>
/// Update an existing organizationProfile
/// </summary>
public sealed record UpdateOrganizationProfileCommand(
    Guid Id,
    Guid ContactId,
    string LegalName,
    string? TaxId
) : ICommand, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["OrganizationProfiles:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "organization-profiles" key.
    /// This full replacement includes nullable TaxId, whose null value is a meaningful clear.
    /// Blanket enforcement avoids treating CLR defaults as proof that a restricted value was omitted.
    /// </summary>
    public string RestrictableResource => "organization-profiles";
}

/// <summary>Update the canonical fields on an existing Contact and its Organization profile.</summary>
public sealed record UpdateOrganizationCommand(
    Guid ContactId,
    string LegalName,
    string? DisplayName = null,
    string? TaxId = null
) : ICommand, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; init; }
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["Contacts:", "OrganizationProfiles:"];
    public string RestrictableResource => "organization-profiles";
}

/// <summary>
/// Delete a organizationProfile (soft delete)
/// </summary>
public sealed record DeletePartyOrganizationCommand(Guid Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["OrganizationProfiles:"];
}
