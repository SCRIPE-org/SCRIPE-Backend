using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateCurrentAdminSettingsCommand"/> command.
/// Integrates with atomic database tracking changes, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class UpdateCurrentAdminSettingsCommandHandler
    : IRequestHandler<UpdateCurrentAdminSettingsCommand, Result>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateCurrentAdminSettingsCommandHandler"/>.
    /// </summary>
    public UpdateCurrentAdminSettingsCommandHandler(
        IAdminRepository adminRepository,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    /// <summary>
    /// Updates personalization settings JSON for the currently authenticated administrator.
    /// </summary>
    public async Task<Result> Handle(
        UpdateCurrentAdminSettingsCommand request,
        CancellationToken ct
    )
    {
        var admin = await _adminRepository.GetByIdTrackedIgnoreFiltersAsync(
            _currentUser.Id!.Value,
            ct
        );
        if (admin == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        if (
            request.RowVersion is { Length: > 0 }
            && admin.RowVersion is { Length: > 0 }
            && !admin.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The administrator settings were modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        admin.UpdateAdminSettings(request.AdminSettingsJson);
        _adminRepository.Update(admin);
        admin.AdvanceRowVersion();
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The administrator settings were modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        return Result.Success();
    }
}
