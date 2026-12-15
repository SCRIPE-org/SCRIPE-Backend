using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Validation;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateCurrentAdminSettingsCommand"/> command.
/// Enforces tenant <c>AllowAdminThemeOverride</c> policy, <c>AllowedAdminSettingsJson</c> key whitelist,
/// impersonation lockdown, and strict <see cref="DashboardThemeJsonValidator"/> sanitization.
/// </summary>
public sealed class UpdateCurrentAdminSettingsCommandHandler
    : IRequestHandler<UpdateCurrentAdminSettingsCommand, Result>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ITenantRepository? _tenantRepository;
    private readonly IFeatureChecker? _featureChecker;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateCurrentAdminSettingsCommandHandler"/>.
    /// </summary>
    public UpdateCurrentAdminSettingsCommandHandler(
        IAdminRepository adminRepository,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ITenantRepository? tenantRepository = null,
        IFeatureChecker? featureChecker = null
    )
    {
        _adminRepository = adminRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
        _tenantRepository = tenantRepository;
        _featureChecker = featureChecker;
    }

    /// <summary>
    /// Updates personalization settings JSON for the currently authenticated administrator.
    /// </summary>
    public async Task<Result> Handle(
        UpdateCurrentAdminSettingsCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.impersonationWriteForbidden"]);
        }

        if (_currentUser.Id is not Guid adminId || adminId == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);
        }

        var admin = await _adminRepository.GetByIdTrackedIgnoreFiltersAsync(adminId, ct);
        if (admin == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        var targetTenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId;
        if (
            await AdminSettingsOverridePolicyHelper.ValidateOverridePolicyAsync(
                targetTenantId,
                request.AdminSettingsJson,
                _featureChecker,
                _tenantRepository,
                ct
            ) is
            { } overrideErr
        )
        {
            return overrideErr;
        }

        string? sanitizedSettingsJson = null;
        if (request.AdminSettingsJson != null)
        {
            var validationResult = DashboardThemeJsonValidator.TryValidateStrict(
                request.AdminSettingsJson,
                nameof(request.AdminSettingsJson),
                maxLength: 10000
            );
            if (!validationResult.IsValid)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    validationResult.ErrorMessage ?? "Invalid admin settings JSON."
                );
            }
            sanitizedSettingsJson = validationResult.SanitizedJson;
            if (sanitizedSettingsJson is { Length: > 10000 })
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Administrator settings exceed the stored size limit after sanitization."
                );
            }
        }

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

        admin.UpdateAdminSettings(sanitizedSettingsJson);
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
