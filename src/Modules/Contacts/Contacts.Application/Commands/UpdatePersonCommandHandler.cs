using System;
using System.Linq;
using AstraFlow.Mediator;
using Contacts.Application.Abstractions;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;

namespace Contacts.Application.Commands;

/// <summary>Updates a canonical Person identity without reassigning its tenant or Contact link.</summary>
public sealed class UpdatePersonCommandHandler : IRequestHandler<UpdatePersonCommand, Result>
{
    private readonly IContactRepository _contacts;
    private readonly IPersonProfileRepository _people;
    private readonly IContactsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _localizer;

    public UpdatePersonCommandHandler(
        IContactRepository contacts,
        IPersonProfileRepository people,
        IContactsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _contacts = contacts;
        _people = people;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _localizer = localizer;
    }

    public async Task<Result> Handle(UpdatePersonCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        if (request.ContactId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _localizer["entity.invalidId", new { entity = _localizer.Entity("contact") }]
            );
        }

        var contact = await _contacts.GetByIdAsync(request.ContactId, ct);
        if (contact is null || contact.IsDeleted || contact.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("contact"));
        }

        if (contact.Type != ContactType.Person)
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "Only a Person Contact can use the Person update route."
            );
        }

        // The typed replacement endpoint requires the version read with the profile. Without it,
        // a stale client could overwrite newer identity fields even though EF protects only
        // simultaneous writes made after this handler loads the current row.
        if (request.RowVersion is not { Length: 16 })
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "A 16-byte RowVersion from the current Contact profile is required."
            );
        }

        if (!MatchesCurrentVersion(contact.RowVersion, request.RowVersion))
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The Contact was changed after it was read. Reload the profile and retry the update."
            );
        }

        var person = await _people.GetByContactIdForUpdateAsync(contact.Id, ct);
        if (
            person is null
            || person.IsDeleted
            || person.TenantId != tenantId
            || person.ContactId != contact.Id
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("contactProfile"));
        }

        var previousFullName = person.FullName;
        person.FullName = request.FullName;
        person.GivenName = NullIfWhiteSpace(request.GivenName);
        person.MiddleNames = NullIfWhiteSpace(request.MiddleNames);
        person.FamilyName = NullIfWhiteSpace(request.FamilyName);
        if (request.DateOfBirth.HasValue || request.IsMinor.HasValue)
        {
            person.DateOfBirth = NormalizeUtc(request.DateOfBirth);
        }
        if (request.IsMinor.HasValue)
        {
            person.IsMinor = request.IsMinor.Value;
        }

        // A custom display name remains independent. When it was only the creation default,
        // keep it aligned with the canonical FullName after a rename.
        if (!string.IsNullOrWhiteSpace(request.DisplayName))
        {
            contact.DisplayName = request.DisplayName;
        }
        else if (
            string.IsNullOrWhiteSpace(contact.DisplayName)
            || string.Equals(contact.DisplayName, previousFullName, StringComparison.Ordinal)
        )
        {
            contact.DisplayName = request.FullName;
        }

        contact.AdvanceRowVersion();
        var outcome = await _unitOfWork.SaveContactUpdateChangesAsync(ct);
        return outcome == ContactUpdateSaveOutcome.Saved
            ? Result.Success()
            : Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The Contact was changed by another update. Reload the profile and retry."
            );
    }

    private static DateTime? NormalizeUtc(DateTime? value) =>
        value.HasValue
            ? (
                value.Value.Kind == DateTimeKind.Unspecified
                    ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
                    : value.Value.ToUniversalTime()
            )
            : null;

    private static bool MatchesCurrentVersion(byte[]? current, byte[]? requested) =>
        current is not null && requested is not null && current.AsSpan().SequenceEqual(requested);

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}
