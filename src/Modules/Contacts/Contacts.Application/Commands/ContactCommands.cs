using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Contacts.Application.Commands;

/// <summary>
/// Create a new contact
/// </summary>
public sealed record CreateContactCommand(
    ContactType Type,
    string DisplayName,
    Guid? LinkedUserId,
    Guid? LinkedCustomerAccountId,
    string? IdempotencyKey = null
) : ICommand<Guid>, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["Contacts:"];
    public string RestrictableResource => "contacts";
}

/// <summary>
/// Update an existing contact
/// </summary>
public sealed record UpdateContactCommand(
    Guid Id,
    ContactType Type,
    string DisplayName,
    Guid? LinkedUserId,
    Guid? LinkedCustomerAccountId
) : ICommand, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["Contacts:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "contacts" key. This full
    /// replacement fails closed if any Contact field is restricted; CLR defaults cannot establish
    /// whether a restricted field was omitted or intentionally written.
    /// </summary>
    public string RestrictableResource => "contacts";
}

/// <summary>
/// Delete a contact (soft delete)
/// </summary>
public sealed record DeleteContactCommand(Guid Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate =>
        ["Contacts:", "ContactPoints:", "PersonProfiles:", "OrganizationProfiles:"];
}
