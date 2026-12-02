using System;
using System.Linq;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>Updates a canonical Person identity without reassigning its tenant or Party link.</summary>
public sealed class UpdatePersonCommandHandler : IRequestHandler<UpdatePersonCommand, Result>
{
    private readonly IPartyRepository _parties;
    private readonly IPartyPersonRepository _people;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _localizer;

    public UpdatePersonCommandHandler(
        IPartyRepository parties,
        IPartyPersonRepository people,
        IPartyKernelUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _parties = parties;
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

        if (request.PartyId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _localizer["entity.invalidId", new { entity = _localizer.Entity("party") }]
            );
        }

        var party = await _parties.GetByIdAsync(request.PartyId, ct);
        if (party is null || party.IsDeleted || party.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("party"));
        }

        if (party.Type != PartyType.Person)
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "Only a Person Party can use the Person update route."
            );
        }

        // The typed replacement endpoint requires the version read with the profile. Without it,
        // a stale client could overwrite newer identity fields even though EF protects only
        // simultaneous writes made after this handler loads the current row.
        if (request.RowVersion is not { Length: 16 })
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "A 16-byte RowVersion from the current Party profile is required."
            );
        }

        if (!MatchesCurrentVersion(party.RowVersion, request.RowVersion))
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The Party was changed after it was read. Reload the profile and retry the update."
            );
        }

        var person = await _people.GetByPartyIdForUpdateAsync(party.Id, ct);
        if (
            person is null
            || person.IsDeleted
            || person.TenantId != tenantId
            || person.PartyId != party.Id
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("partyProfile"));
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
            party.DisplayName = request.DisplayName;
        }
        else if (
            string.IsNullOrWhiteSpace(party.DisplayName)
            || string.Equals(party.DisplayName, previousFullName, StringComparison.Ordinal)
        )
        {
            party.DisplayName = request.FullName;
        }

        party.AdvanceRowVersion();
        var outcome = await _unitOfWork.SavePartyUpdateChangesAsync(ct);
        return outcome == PartyUpdateSaveOutcome.Saved
            ? Result.Success()
            : Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The Party was changed by another update. Reload the profile and retry."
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
