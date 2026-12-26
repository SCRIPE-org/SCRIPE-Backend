using AstraFlow.Mediator;
using Contacts.Application.Abstractions;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;

namespace Contacts.Application.Commands;

/// <summary>Updates a canonical Organization identity without reassigning its tenant or Contact link.</summary>
public sealed class UpdateOrganizationCommandHandler
    : IRequestHandler<UpdateOrganizationCommand, Result>
{
    private readonly IContactRepository _parties;
    private readonly IOrganizationProfileRepository _organizations;
    private readonly IContactsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _localizer;

    public UpdateOrganizationCommandHandler(
        IContactRepository parties,
        IOrganizationProfileRepository organizations,
        IContactsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _parties = parties;
        _organizations = organizations;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _localizer = localizer;
    }

    public async Task<Result> Handle(UpdateOrganizationCommand request, CancellationToken ct)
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
                _localizer["entity.invalidId", new { entity = _localizer.Entity("party") }]
            );
        }

        var party = await _parties.GetByIdAsync(request.ContactId, ct);
        if (party is null || party.IsDeleted || party.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("party"));
        }

        if (party.Type != ContactType.Organization)
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "Only an Organization Contact can use the Organization update route."
            );
        }

        if (
            request.RowVersion is not null
            && !MatchesCurrentVersion(party.RowVersion, request.RowVersion)
        )
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The Contact was changed after it was read. Reload the profile and retry the update."
            );
        }

        var organization = await _organizations.GetByContactIdForUpdateAsync(party.Id, ct);
        if (
            organization is null
            || organization.IsDeleted
            || organization.TenantId != tenantId
            || organization.ContactId != party.Id
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("partyProfile"));
        }

        var previousLegalName = organization.LegalName;
        organization.LegalName = request.LegalName;
        organization.TaxId = NullIfWhiteSpace(request.TaxId);

        if (!string.IsNullOrWhiteSpace(request.DisplayName))
        {
            party.DisplayName = request.DisplayName;
        }
        else if (
            string.IsNullOrWhiteSpace(party.DisplayName)
            || string.Equals(party.DisplayName, previousLegalName, StringComparison.Ordinal)
        )
        {
            party.DisplayName = request.LegalName;
        }

        party.AdvanceRowVersion();
        var outcome = await _unitOfWork.SaveContactUpdateChangesAsync(ct);
        return outcome == ContactUpdateSaveOutcome.Saved
            ? Result.Success()
            : Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The Contact was changed by another update. Reload the profile and retry."
            );
    }

    private static bool MatchesCurrentVersion(byte[]? current, byte[]? requested) =>
        current is not null && requested is not null && current.AsSpan().SequenceEqual(requested);

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
