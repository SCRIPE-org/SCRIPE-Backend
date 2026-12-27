using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Validation;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateCurrentUserSettingsCommand"/> command.
/// Enforces tenant <c>AllowUserThemeOverride</c> policy, <c>AllowedUserSettingsJson</c> key whitelist,
/// impersonation lockdown, and strict <see cref="DashboardThemeJsonValidator"/> sanitization.
/// </summary>
public sealed class UpdateCurrentUserSettingsCommandHandler
    : IRequestHandler<UpdateCurrentUserSettingsCommand, Result>
{
    private readonly IUserRepository _userRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ITenantRepository? _tenantRepository;
    private readonly IFeatureChecker? _featureChecker;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateCurrentUserSettingsCommandHandler"/>.
    /// </summary>
    public UpdateCurrentUserSettingsCommandHandler(
        IUserRepository userRepository,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ITenantRepository? tenantRepository = null,
        IFeatureChecker? featureChecker = null
    )
    {
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
        _tenantRepository = tenantRepository;
        _featureChecker = featureChecker;
    }

    /// <summary>
    /// Updates personalization settings JSON for the currently authenticated operator.
    /// </summary>
    public async Task<Result> Handle(
        UpdateCurrentUserSettingsCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.IsImpersonating)
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.impersonationWriteForbidden"]);
        }

        if (_currentUser.Id is not Guid userId || userId == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);
        }

        var user = await _userRepository.GetByIdTrackedIgnoreFiltersAsync(userId, ct);
        if (user == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        var targetTenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId;
        if (
            await UserSettingsOverridePolicyHelper.ValidateOverridePolicyAsync(
                targetTenantId,
                request.UserSettingsJson,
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
        if (request.UserSettingsJson != null)
        {
            var validationResult = DashboardThemeJsonValidator.TryValidateStrict(
                request.UserSettingsJson,
                nameof(request.UserSettingsJson),
                maxLength: 10000
            );
            if (!validationResult.IsValid)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    validationResult.ErrorMessage ?? "Invalid user settings JSON."
                );
            }
            sanitizedSettingsJson = validationResult.SanitizedJson;
            if (sanitizedSettingsJson is { Length: > 10000 })
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Operator settings exceed the stored size limit after sanitization."
                );
            }
        }

        if (
            request.RowVersion is { Length: > 0 }
            && user.RowVersion is { Length: > 0 }
            && !user.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The operator settings were modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        user.UpdateUserSettings(sanitizedSettingsJson);
        _userRepository.Update(user);
        user.AdvanceRowVersion();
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
                    ? "The operator settings were modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        return Result.Success();
    }
}
