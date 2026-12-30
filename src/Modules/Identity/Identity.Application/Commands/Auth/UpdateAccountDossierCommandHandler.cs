using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Application.Services;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for <see cref="UpdateAccountDossierCommand"/> — self-service B2B profile &amp; custom fields update.
/// </summary>
public sealed partial class UpdateAccountDossierCommandHandler
    : IRequestHandler<UpdateAccountDossierCommand, Result<AccountDossierDto>>
{
    private readonly IUserRepository _userRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly IMemoryCache? _cache;
    private readonly ISetupAccountCustomFieldService? _customFieldService;
    private readonly INotificationService? _notificationService;
    private readonly ISender? _sender;
    private readonly ISudoService? _sudoService;
    private readonly IOtpService? _otpService;
    private readonly ILogger<UpdateAccountDossierCommandHandler>? _logger;
    private readonly IIdEncryptionService? _idEncryption;
    private readonly IBranchOperationsReader? _branchReader;
    private readonly IOperationalScopeAccessResolver? _scopeAccessResolver;
    private readonly ICurrentUser? _currentUser;
    private readonly ITenantRepository? _tenantRepository;
    private readonly IFeatureChecker? _featureChecker;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateAccountDossierCommandHandler"/> class.
    /// </summary>
    public UpdateAccountDossierCommandHandler(
        IUserRepository userRepository,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer,
        IMemoryCache? cache = null,
        ISetupAccountCustomFieldService? customFieldService = null,
        INotificationService? notificationService = null,
        ISender? sender = null,
        ISudoService? sudoService = null,
        IOtpService? otpService = null,
        ILogger<UpdateAccountDossierCommandHandler>? logger = null,
        IIdEncryptionService? idEncryption = null,
        IBranchOperationsReader? branchReader = null,
        IOperationalScopeAccessResolver? scopeAccessResolver = null,
        ICurrentUser? currentUser = null,
        ITenantRepository? tenantRepository = null,
        IFeatureChecker? featureChecker = null
    )
    {
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
        _cache = cache;
        _customFieldService = customFieldService;
        _notificationService = notificationService;
        _sender = sender;
        _sudoService = sudoService;
        _otpService = otpService;
        _logger = logger;
        _idEncryption = idEncryption;
        _branchReader = branchReader;
        _scopeAccessResolver = scopeAccessResolver;
        _currentUser = currentUser;
        _tenantRepository = tenantRepository;
        _featureChecker = featureChecker;
    }

    /// <summary>
    /// Updates the current operator's dossier fields and returns the refreshed dossier projection.
    /// </summary>
    public async Task<Result<AccountDossierDto>> Handle(
        UpdateAccountDossierCommand request,
        CancellationToken ct
    )
    {
        var user = await _userRepository.GetByIdAsync(request.UserId, ct);
        if (user == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        if (
            request.RowVersion is { Length: > 0 }
            && user.RowVersion is { Length: > 0 }
            && !user.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The account dossier was modified by another operation. Please refresh and retry."
            );
        }

        var changes = new List<string>();
        var incomingEmail = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        var emailChanged =
            incomingEmail is not null
            && !string.Equals(incomingEmail, user.Email, StringComparison.OrdinalIgnoreCase);

        var incomingUsername = string.IsNullOrWhiteSpace(request.Username)
            ? null
            : request.Username.Trim();
        var usernameChanged =
            incomingUsername is not null
            && !string.Equals(incomingUsername, user.Username, StringComparison.OrdinalIgnoreCase);

        var identityChanged = emailChanged || usernameChanged;

        if (identityChanged)
        {
            var identityValidationError = await ValidateIdentityChangeAsync(
                user,
                request,
                incomingEmail,
                incomingUsername,
                emailChanged,
                usernameChanged,
                ct
            );
            if (identityValidationError is not null)
                return identityValidationError;
        }

        if (emailChanged)
        {
            changes.Add($"Email: '{user.Email}' → '{incomingEmail}'");
            user.Email = incomingEmail!;
            user.IsAccountActivated = true;
        }

        if (usernameChanged)
        {
            changes.Add($"Username: '{user.Username}' → '{incomingUsername}'");
            user.Username = incomingUsername!;
        }

        if (request.FirstName != null && request.FirstName != user.FirstName)
        {
            changes.Add($"FirstName: '{user.FirstName}' → '{request.FirstName}'");
            user.FirstName = request.FirstName;
        }

        if (request.LastName != null && request.LastName != user.LastName)
        {
            changes.Add($"LastName: '{user.LastName}' → '{request.LastName}'");
            user.LastName = request.LastName;
        }

        if (request.PhoneNumber != null && request.PhoneNumber != user.PhoneNumber)
        {
            changes.Add($"PhoneNumber: '{user.PhoneNumber}' → '{request.PhoneNumber}'");
            user.PhoneNumber = request.PhoneNumber;
        }

        if (request.Bio != null && request.Bio != user.Bio)
        {
            changes.Add("Bio updated");
            user.Bio = request.Bio;
        }

        if (request.StaffCode != null && request.StaffCode != user.StaffCode)
        {
            changes.Add($"StaffCode: '{user.StaffCode}' → '{request.StaffCode}'");
            user.StaffCode = request.StaffCode;
        }

        if (request.ClubAffiliation != null && request.ClubAffiliation != user.ClubAffiliation)
        {
            changes.Add(
                $"ClubAffiliation: '{user.ClubAffiliation}' → '{request.ClubAffiliation}'"
            );
            user.ClubAffiliation = request.ClubAffiliation;
        }

        var branchError = await ApplyBranchSelectionAsync(user, request, changes, ct);
        if (branchError is not null)
        {
            return branchError;
        }

        if (
            request.IsAvailableForOperations.HasValue
            && request.IsAvailableForOperations.Value != user.IsAvailableForOperations
        )
        {
            changes.Add(
                $"IsAvailableForOperations: {user.IsAvailableForOperations} → {request.IsAvailableForOperations.Value}"
            );
            user.IsAvailableForOperations = request.IsAvailableForOperations.Value;
        }

        if (
            request.UserSettingsJson != null
            && request.UserSettingsJson != user.UserSettingsJson
        )
        {
            var policyTenantId =
                _currentUser?.EffectiveTenantId ?? _currentUser?.TenantId ?? user.TenantId;
            if (
                await Validation.UserSettingsOverridePolicyHelper.ValidateOverridePolicyAsync(
                    policyTenantId,
                    request.UserSettingsJson,
                    _featureChecker,
                    _tenantRepository,
                    ct
                ) is
                { } policyErr
            )
                return policyErr;
            if (
                Validation.BrandingJsonSanitizer.ValidateAndApplyThemeJson(
                    request.UserSettingsJson,
                    nameof(request.UserSettingsJson),
                    v => user.UserSettingsJson = v,
                    maxLength: 10000
                ) is
                { } settingsErr
            )
                return settingsErr;
            changes.Add("UserSettings updated");
        }

        if (request.CustomFields is { Count: > 0 } && _customFieldService is not null)
        {
            var cfResult = await _customFieldService.SaveFieldsFromSetupAsync(
                "identity.user",
                user.Id,
                user.TenantId,
                request.CustomFields,
                ct
            );
            if (cfResult.IsFailure)
                return cfResult.Error;

            changes.Add("CustomFields updated");
        }

        if (changes.Count == 0)
        {
            return await ResolveDossierAsync(user, ct);
        }

        user.AdvanceRowVersion();

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The account dossier was modified by another operation. Please refresh and retry."
            );
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateException")
        {
            return Error.Conflict(
                "Identity.DuplicateIdentifier",
                "The requested email or username is already claimed by another operator."
            );
        }

        PrincipalResponseCacheHelper.InvalidateUser(_cache, request.UserId);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.ProfileUpdated,
            System.Text.Json.JsonSerializer.Serialize(
                new { UserId = request.UserId, Changes = changes }
            ),
            ct
        );

        if (identityChanged && _notificationService is not null)
        {
            await DispatchIdentityChangeNotificationAsync(user, changes, ct);
        }

        return await ResolveDossierAsync(user, ct);
    }
}
