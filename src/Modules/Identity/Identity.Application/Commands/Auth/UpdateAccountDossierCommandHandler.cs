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
    private readonly IAdminRepository _adminRepository;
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
        IAdminRepository adminRepository,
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
        _adminRepository = adminRepository;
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
    /// Updates the current administrator's dossier fields and returns the refreshed dossier projection.
    /// </summary>
    public async Task<Result<AccountDossierDto>> Handle(
        UpdateAccountDossierCommand request,
        CancellationToken ct
    )
    {
        var admin = await _adminRepository.GetByIdAsync(request.AdminId, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        if (
            request.RowVersion is { Length: > 0 }
            && admin.RowVersion is { Length: > 0 }
            && !admin.RowVersion.SequenceEqual(request.RowVersion)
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
            && !string.Equals(incomingEmail, admin.Email, StringComparison.OrdinalIgnoreCase);

        var incomingUsername = string.IsNullOrWhiteSpace(request.Username)
            ? null
            : request.Username.Trim();
        var usernameChanged =
            incomingUsername is not null
            && !string.Equals(incomingUsername, admin.Username, StringComparison.OrdinalIgnoreCase);

        var identityChanged = emailChanged || usernameChanged;

        if (identityChanged)
        {
            var identityValidationError = await ValidateIdentityChangeAsync(
                admin,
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
            changes.Add($"Email: '{admin.Email}' → '{incomingEmail}'");
            admin.Email = incomingEmail!;
            admin.IsAccountActivated = true;
        }

        if (usernameChanged)
        {
            changes.Add($"Username: '{admin.Username}' → '{incomingUsername}'");
            admin.Username = incomingUsername!;
        }

        if (request.FirstName != null && request.FirstName != admin.FirstName)
        {
            changes.Add($"FirstName: '{admin.FirstName}' → '{request.FirstName}'");
            admin.FirstName = request.FirstName;
        }

        if (request.LastName != null && request.LastName != admin.LastName)
        {
            changes.Add($"LastName: '{admin.LastName}' → '{request.LastName}'");
            admin.LastName = request.LastName;
        }

        if (request.PhoneNumber != null && request.PhoneNumber != admin.PhoneNumber)
        {
            changes.Add($"PhoneNumber: '{admin.PhoneNumber}' → '{request.PhoneNumber}'");
            admin.PhoneNumber = request.PhoneNumber;
        }

        if (request.Bio != null && request.Bio != admin.Bio)
        {
            changes.Add("Bio updated");
            admin.Bio = request.Bio;
        }

        if (request.StaffCode != null && request.StaffCode != admin.StaffCode)
        {
            changes.Add($"StaffCode: '{admin.StaffCode}' → '{request.StaffCode}'");
            admin.StaffCode = request.StaffCode;
        }

        if (request.ClubAffiliation != null && request.ClubAffiliation != admin.ClubAffiliation)
        {
            changes.Add(
                $"ClubAffiliation: '{admin.ClubAffiliation}' → '{request.ClubAffiliation}'"
            );
            admin.ClubAffiliation = request.ClubAffiliation;
        }

        var branchError = await ApplyBranchSelectionAsync(admin, request, changes, ct);
        if (branchError is not null)
        {
            return branchError;
        }

        if (
            request.IsAvailableForOperations.HasValue
            && request.IsAvailableForOperations.Value != admin.IsAvailableForOperations
        )
        {
            changes.Add(
                $"IsAvailableForOperations: {admin.IsAvailableForOperations} → {request.IsAvailableForOperations.Value}"
            );
            admin.IsAvailableForOperations = request.IsAvailableForOperations.Value;
        }

        if (
            request.AdminSettingsJson != null
            && request.AdminSettingsJson != admin.AdminSettingsJson
        )
        {
            var policyTenantId = _currentUser?.EffectiveTenantId
                ?? _currentUser?.TenantId
                ?? admin.TenantId;
            if (
                await Validation.AdminSettingsOverridePolicyHelper.ValidateOverridePolicyAsync(
                    policyTenantId,
                    request.AdminSettingsJson,
                    _featureChecker,
                    _tenantRepository,
                    ct
                ) is
                { } policyErr
            )
                return policyErr;
            if (
                Validation.BrandingJsonSanitizer.ValidateAndApplyThemeJson(
                    request.AdminSettingsJson,
                    nameof(request.AdminSettingsJson),
                    v => admin.AdminSettingsJson = v,
                    maxLength: 10000
                ) is
                { } settingsErr
            )
                return settingsErr;
            changes.Add("AdminSettings updated");
        }

        if (request.CustomFields is { Count: > 0 } && _customFieldService is not null)
        {
            var cfResult = await _customFieldService.SaveFieldsFromSetupAsync(
                "identity.admin",
                admin.Id,
                admin.TenantId,
                request.CustomFields,
                ct
            );
            if (cfResult.IsFailure)
                return cfResult.Error;

            changes.Add("CustomFields updated");
        }

        if (changes.Count == 0)
        {
            return await ResolveDossierAsync(admin, ct);
        }

        admin.AdvanceRowVersion();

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
                "The requested email or username is already claimed by another administrator."
            );
        }

        PrincipalResponseCacheHelper.InvalidateAdmin(_cache, request.AdminId);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.ProfileUpdated,
            System.Text.Json.JsonSerializer.Serialize(
                new { AdminId = request.AdminId, Changes = changes }
            ),
            ct
        );

        if (identityChanged && _notificationService is not null)
        {
            await DispatchIdentityChangeNotificationAsync(admin, changes, ct);
        }

        return await ResolveDossierAsync(admin, ct);
    }
}
