using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Idempotency;

namespace Contacts.Application.Commands;

/// <summary>
/// Wire-boundary command that dispatches <see cref="CreateOrganizationCommand"/> and returns the
/// encrypted canonical Contact ID while preserving idempotent replay semantics.
/// </summary>
[IdempotencyExempt(
    "Delegates directly to CreateOrganizationCommand which owns transactional idempotency."
)]
public sealed record OrganizationCreateWireCommand(
    string LegalName,
    string? DisplayName,
    string? TaxId = null
) : ICommand<string>, IRequireFeature
{
    public string RequiredFeatureName => "Contacts.Enabled";
}

/// <summary>
/// Wire-boundary command that dispatches <see cref="CreatePersonCommand"/> and returns the
/// encrypted canonical Contact ID while preserving idempotent replay semantics.
/// </summary>
[IdempotencyExempt(
    "Delegates directly to CreatePersonCommand which owns transactional idempotency."
)]
public sealed record PersonCreateWireCommand(
    string FullName,
    string? DisplayName,
    string? GivenName = null,
    string? MiddleNames = null,
    string? FamilyName = null,
    DateTime? DateOfBirth = null,
    bool IsMinor = false
) : ICommand<string>, IRequireFeature
{
    public string RequiredFeatureName => "Contacts.Enabled";
}

/// <summary>
/// Wire-boundary command that strictly decrypts optional linked principal references before
/// dispatching <see cref="UpdateContactCommand"/>.
/// </summary>
[IdempotencyExempt(
    "Delegates directly to UpdateContactCommand after strict encrypted ID resolution."
)]
public sealed record ContactUpdateWireCommand(
    Guid Id,
    ContactType Type,
    string DisplayName,
    string? LinkedUserId,
    string? LinkedCustomerAccountId,
    byte[]? RowVersion = null
) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Contacts.Enabled";
}

/// <summary>
/// Wire-boundary command that decrypts <paramref name="ContactId"/> before dispatching
/// <see cref="CreatePersonProfileCommand"/> and encrypts the returned profile ID.
/// </summary>
[IdempotencyExempt(
    "Delegates directly to CreatePersonProfileCommand after strict encrypted ID resolution."
)]
public sealed record PersonProfileCreateWireCommand(
    string ContactId,
    string FirstName,
    string LastName,
    DateTime? DateOfBirth,
    bool IsMinor
) : ICommand<string>, IRequireFeature
{
    public string RequiredFeatureName => "Contacts.Enabled";
}

/// <summary>
/// Wire-boundary command that decrypts <paramref name="ContactId"/> before dispatching
/// <see cref="UpdatePersonProfileCommand"/>.
/// </summary>
[IdempotencyExempt(
    "Delegates directly to UpdatePersonProfileCommand after strict encrypted ID resolution."
)]
public sealed record PersonProfileUpdateWireCommand(
    Guid Id,
    string ContactId,
    string FirstName,
    string LastName,
    DateTime? DateOfBirth,
    bool IsMinor,
    byte[]? RowVersion = null
) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Contacts.Enabled";
}

/// <summary>
/// Wire-boundary command that decrypts <paramref name="ContactId"/> before dispatching
/// <see cref="CreateOrganizationProfileCommand"/> and encrypts the returned profile ID.
/// </summary>
[IdempotencyExempt(
    "Delegates directly to CreateOrganizationProfileCommand after strict encrypted ID resolution."
)]
public sealed record OrganizationProfileCreateWireCommand(
    string ContactId,
    string LegalName,
    string? TaxId
) : ICommand<string>, IRequireFeature
{
    public string RequiredFeatureName => "Contacts.Enabled";
}

/// <summary>
/// Wire-boundary command that decrypts <paramref name="ContactId"/> before dispatching
/// <see cref="UpdateOrganizationProfileCommand"/>.
/// </summary>
[IdempotencyExempt(
    "Delegates directly to UpdateOrganizationProfileCommand after strict encrypted ID resolution."
)]
public sealed record OrganizationProfileUpdateWireCommand(
    Guid Id,
    string ContactId,
    string LegalName,
    string? TaxId,
    byte[]? RowVersion = null
) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Contacts.Enabled";
}

/// <summary>
/// Wire-boundary command that decrypts <paramref name="ContactId"/> before dispatching
/// <see cref="CreateContactRoleCommand"/> and encrypts the returned role ID.
/// </summary>
[IdempotencyExempt(
    "Delegates directly to CreateContactRoleCommand after strict encrypted ID resolution."
)]
public sealed record ContactRoleCreateWireCommand(
    string ContactId,
    ContactRoleType RoleType,
    DateTime ValidFrom,
    DateTime? ValidTo
) : ICommand<string>, IRequireFeature
{
    public string RequiredFeatureName => "Contacts.Enabled";
}

/// <summary>
/// Wire-boundary command that decrypts <paramref name="ContactId"/> before dispatching
/// <see cref="UpdateContactRoleCommand"/>.
/// </summary>
[IdempotencyExempt(
    "Delegates directly to UpdateContactRoleCommand after strict encrypted ID resolution."
)]
public sealed record ContactRoleUpdateWireCommand(
    Guid Id,
    string ContactId,
    ContactRoleType RoleType,
    DateTime ValidFrom,
    DateTime? ValidTo,
    byte[]? RowVersion = null
) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Contacts.Enabled";
}

/// <summary>
/// Wire-boundary command that decrypts source and target Contact references before dispatching
/// <see cref="CreateContactRelationshipCommand"/> and encrypts the returned relationship ID.
/// </summary>
[IdempotencyExempt(
    "Delegates directly to CreateContactRelationshipCommand after strict encrypted ID resolution."
)]
public sealed record ContactRelationshipCreateWireCommand(
    string SourceContactId,
    string TargetContactId,
    ContactRelationshipType RelationshipType,
    DateTime ValidFrom,
    DateTime? ValidTo
) : ICommand<string>, IRequireFeature
{
    public string RequiredFeatureName => "Contacts.Enabled";
}

/// <summary>
/// Wire-boundary command that decrypts source and target Contact references before dispatching
/// <see cref="UpdateContactRelationshipCommand"/>.
/// </summary>
[IdempotencyExempt(
    "Delegates directly to UpdateContactRelationshipCommand after strict encrypted ID resolution."
)]
public sealed record ContactRelationshipUpdateWireCommand(
    Guid Id,
    string SourceContactId,
    string TargetContactId,
    ContactRelationshipType RelationshipType,
    DateTime ValidFrom,
    DateTime? ValidTo,
    byte[]? RowVersion = null
) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Contacts.Enabled";
}

/// <summary>
/// Wire-boundary command that decrypts <paramref name="ContactId"/> before dispatching
/// <see cref="CreateContactPointCommand"/> and encrypts the returned ID while preserving replay.
/// </summary>
[IdempotencyExempt(
    "Delegates directly to CreateContactPointCommand after strict encrypted ID resolution."
)]
public sealed record ContactPointCreateWireCommand(
    string ContactId,
    ContactPointType Type,
    string Value,
    bool IsPrimary
) : ICommand<string>, IRequireFeature
{
    public string RequiredFeatureName => "Contacts.Enabled";
}

/// <summary>
/// Wire-boundary command that decrypts <paramref name="ContactId"/> before dispatching
/// <see cref="UpdateContactPointCommand"/>.
/// </summary>
[IdempotencyExempt(
    "Delegates directly to UpdateContactPointCommand after strict encrypted ID resolution."
)]
public sealed record ContactPointUpdateWireCommand(
    Guid Id,
    string ContactId,
    ContactPointType Type,
    string Value,
    bool IsPrimary,
    byte[]? RowVersion = null
) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Contacts.Enabled";
}

/// <summary>
/// Wire-boundary command that decrypts primary and duplicate Contact references before dispatching
/// <see cref="CreateMergeCandidateCommand"/> and encrypts the returned merge candidate ID.
/// </summary>
[IdempotencyExempt(
    "Delegates directly to CreateMergeCandidateCommand after strict encrypted ID resolution."
)]
public sealed record MergeCandidateCreateWireCommand(
    string PrimaryContactId,
    string DuplicateContactId,
    MergeCandidateStatus Status,
    decimal MatchScore,
    string? Reason
) : ICommand<string>, IRequireFeature
{
    public string RequiredFeatureName => "Contacts.Enabled";
}

/// <summary>
/// Wire-boundary command that decrypts primary and duplicate Contact references before dispatching
/// <see cref="UpdateMergeCandidateCommand"/>.
/// </summary>
[IdempotencyExempt(
    "Delegates directly to UpdateMergeCandidateCommand after strict encrypted ID resolution."
)]
public sealed record MergeCandidateUpdateWireCommand(
    Guid Id,
    string PrimaryContactId,
    string DuplicateContactId,
    MergeCandidateStatus Status,
    decimal MatchScore,
    string? Reason,
    byte[]? RowVersion = null
) : ICommand, IRequireFeature
{
    public string RequiredFeatureName => "Contacts.Enabled";
}
