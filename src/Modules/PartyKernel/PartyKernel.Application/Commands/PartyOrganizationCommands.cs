using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Create a new partyOrganization
/// </summary>
public sealed record CreatePartyOrganizationCommand(Guid PartyId, string LegalName, string? TaxId)
    : ICommand<Guid>,
        IInvalidatesCache,
        IRequireFeature,
        IBlanketRestrictedWrite,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyOrganizations:"];
    public string RestrictableResource => "partyorganizations";
}

/// <summary>
/// Update an existing partyOrganization
/// </summary>
public sealed record UpdatePartyOrganizationCommand(
    Guid Id,
    Guid PartyId,
    string LegalName,
    string? TaxId
) : ICommand, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyOrganizations:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "partyorganizations" key.
    /// This full replacement includes nullable TaxId, whose null value is a meaningful clear.
    /// Blanket enforcement avoids treating CLR defaults as proof that a restricted value was omitted.
    /// </summary>
    public string RestrictableResource => "partyorganizations";
}

/// <summary>Update the canonical fields on an existing Party and its Organization profile.</summary>
public sealed record UpdateOrganizationCommand(
    Guid PartyId,
    string LegalName,
    string? DisplayName = null,
    string? TaxId = null
) : ICommand, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; init; }
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["Parties:", "PartyOrganizations:"];
    public string RestrictableResource => "party-organizations";
}

/// <summary>
/// Delete a partyOrganization (soft delete)
/// </summary>
public sealed record DeletePartyOrganizationCommand(Guid Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["PartyOrganizations:"];
}
