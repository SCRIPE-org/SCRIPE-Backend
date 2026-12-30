using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Contacts.Application.Commands;

/// <summary>
/// Create a new personProfile
/// </summary>
public sealed record CreatePersonProfileCommand(
    Guid ContactId,
    string FirstName,
    string LastName,
    DateTime? DateOfBirth,
    bool IsMinor
) : ICommand<Guid>, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["PersonProfiles:"];
    public string RestrictableResource => "person-profiles";
}

/// <summary>
/// Update an existing personProfile
/// </summary>
public sealed record UpdatePersonProfileCommand(
    Guid Id,
    Guid ContactId,
    string? FirstName,
    string? LastName,
    DateTime? DateOfBirth,
    bool IsMinor
) : ICommand, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["PersonProfiles:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the canonical permission resource
    /// <c>contact-people</c> used by this controller and its permission definitions. This request is
    /// a full replacement, not a patch: null DateOfBirth and false IsMinor are meaningful writes.
    /// Per-property reflection cannot distinguish either from an omitted/default value, so the
    /// blanket marker rejects the entire update whenever any field on this resource is restricted.
    /// </summary>
    public string RestrictableResource => "person-profiles";
}

/// <summary>Update the canonical name fields on an existing Contact and its Person profile.</summary>
public sealed record UpdatePersonCommand(
    Guid ContactId,
    string FullName,
    string? DisplayName,
    string? GivenName,
    string? MiddleNames,
    string? FamilyName,
    DateTime? DateOfBirth = null,
    bool? IsMinor = null
) : ICommand, IInvalidatesCache, IRequireFeature, IBlanketRestrictedWrite, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Optional base64 transport token from the canonical Contact profile response.</summary>
    public byte[]? RowVersion { get; init; }
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["Contacts:", "PersonProfiles:"];
    public string RestrictableResource => "person-profiles";
}

/// <summary>
/// Delete a personProfile (soft delete)
/// </summary>
public sealed record DeletePersonProfileCommand(Guid Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Contacts.Enabled";
    public string[] CachePrefixesToInvalidate => ["PersonProfiles:"];
}
