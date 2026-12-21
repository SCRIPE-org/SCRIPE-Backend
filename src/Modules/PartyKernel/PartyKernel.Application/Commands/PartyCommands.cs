using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Create a new party
/// </summary>
public sealed record CreatePartyCommand(
    PartyType Type,
    string DisplayName,
    Guid? LinkedAdminId,
    Guid? LinkedCustomerAccountId,
    string? IdempotencyKey = null
) : ICommand<Guid>, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["Parties:"];
    public string RestrictableResource => "parties";
}

/// <summary>
/// Update an existing party
/// </summary>
public sealed record UpdatePartyCommand(
    Guid Id,
    PartyType Type,
    string DisplayName,
    Guid? LinkedAdminId,
    Guid? LinkedCustomerAccountId
) : ICommand, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate => ["Parties:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "parties" key. This full
    /// replacement fails closed if any Party field is restricted; CLR defaults cannot establish
    /// whether a restricted field was omitted or intentionally written.
    /// </summary>
    public string RestrictableResource => "parties";
}

/// <summary>
/// Delete a party (soft delete)
/// </summary>
public sealed record DeletePartyCommand(Guid Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "PartyKernel.Enabled";
    public string[] CachePrefixesToInvalidate =>
        ["Parties:", "ContactPoints:", "PartyPeople:", "PartyOrganizations:"];
}
