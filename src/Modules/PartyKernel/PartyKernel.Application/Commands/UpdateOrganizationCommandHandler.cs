using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>Updates a canonical Organization identity without reassigning its tenant or Party link.</summary>
public sealed class UpdateOrganizationCommandHandler
    : IRequestHandler<UpdateOrganizationCommand, Result>
{
    private readonly IPartyRepository _parties;
    private readonly IPartyOrganizationRepository _organizations;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _localizer;

    public UpdateOrganizationCommandHandler(
        IPartyRepository parties,
        IPartyOrganizationRepository organizations,
        IPartyKernelUnitOfWork unitOfWork,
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

        if (party.Type != PartyType.Organization)
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                "Only an Organization Party can use the Organization update route."
            );
        }

        if (
            request.RowVersion is not null
            && !MatchesCurrentVersion(party.RowVersion, request.RowVersion)
        )
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The Party was changed after it was read. Reload the profile and retry the update."
            );
        }

        var organization = await _organizations.GetByPartyIdForUpdateAsync(party.Id, ct);
        if (
            organization is null
            || organization.IsDeleted
            || organization.TenantId != tenantId
            || organization.PartyId != party.Id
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
        var outcome = await _unitOfWork.SavePartyUpdateChangesAsync(ct);
        return outcome == PartyUpdateSaveOutcome.Saved
            ? Result.Success()
            : Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The Party was changed by another update. Reload the profile and retry."
            );
    }

    private static bool MatchesCurrentVersion(byte[]? current, byte[]? requested) =>
        current is not null && requested is not null && current.AsSpan().SequenceEqual(requested);

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
