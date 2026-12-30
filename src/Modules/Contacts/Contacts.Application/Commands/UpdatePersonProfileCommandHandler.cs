using System;
using AstraFlow.Mediator;
using Contacts.Application.Abstractions;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;

namespace Contacts.Application.Commands;

/// <summary>
/// Handler for UpdatePersonProfileCommand
/// </summary>
public sealed class UpdatePersonProfileCommandHandler
    : IRequestHandler<UpdatePersonProfileCommand, Result>
{
    private readonly IPersonProfileRepository _repository;
    private readonly IContactRepository _contactRepository;
    private readonly IContactsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdatePersonProfileCommandHandler(
        IPersonProfileRepository repository,
        IContactRepository contactRepository,
        IContactsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _contactRepository = contactRepository;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdatePersonProfileCommand request, CancellationToken ct)
    {
        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("personProfile") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("personProfile"));
        }

        var contact = await _contactRepository.GetByIdAsync(request.ContactId, ct);
        if (contact == null || contact.IsDeleted || contact.TenantId != entity.TenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("contact"));
        }

        // Type invariant: PersonProfile is the Person-side child table (see
        // CreatePersonProfileCommandHandler for the full rationale) -- also enforced here since
        // Update can reassign ContactId to a different contact.
        if (contact.Type != ContactType.Person)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Only a contact of type Person can have a PersonProfile record."
            );
        }

        if (request.ContactId != entity.ContactId)
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "A Person profile cannot be reassigned to another Contact."
            );
        }

        if (!MatchesCurrentVersion(contact.RowVersion, request.RowVersion))
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The Contact was changed after it was read. Reload the profile and retry the update."
            );
        }

        if (!string.IsNullOrWhiteSpace(entity.FullName))
        {
            // The legacy contract may still update demographic fields, but cannot silently
            // diverge the legacy structured names from the canonical FullName. Blank values
            // are treated as omitted here so older clients can update DOB/minor status for
            // profiles created without legacy FirstName/LastName values.
            if (
                (
                    !string.IsNullOrWhiteSpace(request.FirstName)
                    && request.FirstName != entity.FirstName
                )
                || (
                    !string.IsNullOrWhiteSpace(request.LastName)
                    && request.LastName != entity.LastName
                )
            )
            {
                return Error.Conflict(
                    ErrorCodes.AlreadyExists,
                    "Canonical Person names must be updated through PUT /api/v1/Contacts/people/{contactId}."
                );
            }
        }
        else if (
            string.IsNullOrWhiteSpace(request.FirstName)
            || string.IsNullOrWhiteSpace(request.LastName)
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "FirstName and LastName are required for a legacy Person profile."
            );
        }

        // Pre-empt the DB's real unique index on ContactId (PersonProfileConfiguration.cs) with a
        // clean Conflict instead of an unhandled DbUpdateException at SaveChanges. Excludes
        // this entity's own id so re-saving the same ContactId isn't a false conflict.
        if (
            await _repository.ContactIdExistsAsync(
                request.ContactId,
                entity.TenantId ?? Guid.Empty,
                entity.Id,
                ct
            )
        )
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("personProfile"));
        }

        if (string.IsNullOrWhiteSpace(entity.FullName))
        {
            entity.FirstName = request.FirstName;
            entity.LastName = request.LastName;
        }
        entity.DateOfBirth = request.DateOfBirth;
        entity.IsMinor = request.IsMinor;
        contact.AdvanceRowVersion();

        var outcome = await _unitOfWork.SaveContactUpdateChangesAsync(ct);
        return outcome == ContactUpdateSaveOutcome.Saved
            ? Result.Success()
            : Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The Contact was changed by another update. Reload the profile and retry."
            );
    }

    private static bool MatchesCurrentVersion(byte[]? current, byte[]? requested) =>
        requested is null || current is not null && current.AsSpan().SequenceEqual(requested);
}
