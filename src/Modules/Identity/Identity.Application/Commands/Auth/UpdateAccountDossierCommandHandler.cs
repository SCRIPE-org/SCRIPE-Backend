using System.Net.Mail;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Account;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for <see cref="UpdateAccountDossierCommand"/> — self-service B2B profile &amp; custom fields update.
/// </summary>
public sealed class UpdateAccountDossierCommandHandler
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

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateAccountDossierCommandHandler"/> class.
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
        ILogger<UpdateAccountDossierCommandHandler>? logger = null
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
            if (_sudoService is null)
                return Error.Forbidden("Identity.SudoRequired", "Cryptographic Sudo elevation is required before changing primary email or username.");

            var sudoOutcome = await _sudoService.ValidateCurrentSessionElevationAsync(admin.Id, explicitToken: null, ct);
            if (!sudoOutcome.IsValid)
            {
                return Error.Forbidden(
                    sudoOutcome.FailureCode ?? "Identity.SudoRequired",
                    sudoOutcome.FailureMessage ?? "Cryptographic Sudo elevation is required before changing primary email or username."
                );
            }

            if (emailChanged)
            {
                if (
                    incomingEmail!.Length > 200
                    || !MailAddress.TryCreate(incomingEmail, out var parsed)
                    || !string.Equals(
                        parsed.Address,
                        incomingEmail,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "Please enter a valid email address."
                    );
                }

                var existingByEmail = await _adminRepository.GetByEmailAsync(
                    incomingEmail,
                    admin.TenantId,
                    ct
                );
                if (
                    existingByEmail is not null
                    && existingByEmail.Id != admin.Id
                    && existingByEmail.TenantId == admin.TenantId
                )
                {
                    return Error.Conflict(
                        "Identity.EmailAlreadyExists",
                        "That email address is already registered to another administrator in this workspace."
                    );
                }
            }

            if (usernameChanged)
            {
                if (incomingUsername!.Length > 100)
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "Username must not exceed 100 characters."
                    );
                }

                var usernameExists = await _adminRepository.UsernameExistsAsync(
                    incomingUsername,
                    excludeId: admin.Id,
                    ct
                );
                if (usernameExists)
                {
                    return Error.Conflict(
                        "Identity.UsernameAlreadyExists",
                        "That username is already in use by another administrator."
                    );
                }
            }

            if (_otpService is not null)
            {
                var otpCode = request.VerificationOtpCode?.Trim();
                if (string.IsNullOrWhiteSpace(otpCode))
                {
                    return Error.Validation(
                        "Identity.VerificationOtpRequired",
                        "A verification code is required before changing your primary email or username."
                    );
                }

                var verificationEmail = (emailChanged ? incomingEmail! : admin.Email)
                    .Trim()
                    .ToLowerInvariant();
                if (string.IsNullOrWhiteSpace(verificationEmail))
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "No email address is available to verify this identity change."
                    );
                }

                var otpResult = await _otpService.VerifyOtpAsync(
                    verificationEmail,
                    otpCode,
                    OtpPurpose.EmailVerification,
                    ct
                );
                if (!otpResult.IsValid)
                {
                    return Error.Validation(
                        "Identity.InvalidVerificationOtp",
                        otpResult.ErrorMessage ?? "Invalid or expired verification code."
                    );
                }
            }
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

        if (request.ActiveBranchName != null && request.ActiveBranchName != admin.ActiveBranchName)
        {
            changes.Add(
                $"ActiveBranchName: '{admin.ActiveBranchName}' → '{request.ActiveBranchName}'"
            );
            admin.ActiveBranchName = request.ActiveBranchName;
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
            changes.Add("AdminSettings updated");
            admin.AdminSettingsJson = request.AdminSettingsJson;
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

        _cache?.Remove($"admin:principal:{request.AdminId}:{admin.TenantId?.ToString() ?? "platform"}");
        if (admin.TenantId.HasValue)
            _cache?.Remove($"admin:principal:{request.AdminId}:platform");

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.ProfileUpdated,
            System.Text.Json.JsonSerializer.Serialize(
                new { AdminId = request.AdminId, Changes = changes }
            ),
            ct
        );

        if (identityChanged && _notificationService is not null)
        {
            try
            {
                await _notificationService.SendAsync(
                    "Verified Account Identifier Updated",
                    $"Your primary account identifier was updated ({string.Join(", ", changes)}).",
                    Core.Domain.Enums.NotificationType.Warning,
                    Core.Domain.Enums.NotificationTarget.User,
                    userId: admin.Id,
                    tenantId: admin.TenantId,
                    category: Core.Domain.Enums.NotificationCategory.Security,
                    actionUrl: "/account/dossier",
                    ct: ct
                );
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger?.LogWarning(
                    ex,
                    "Post-commit dossier identity change notification failed for admin {AdminId}.",
                    admin.Id
                );
            }
        }

        return await ResolveDossierAsync(admin, ct);
    }

    private async Task<Result<AccountDossierDto>> ResolveDossierAsync(
        Identity.Domain.Entities.Admin admin,
        CancellationToken ct
    )
    {
        if (_sender is not null)
        {
            var refreshed = await _sender.Send(new GetAccountDossierQuery(), ct);
            if (refreshed.IsSuccess)
                return refreshed;
        }

        return new AccountDossierDto(
            admin.Id.ToString(),
            admin.Username,
            admin.Email,
            admin.IsAccountActivated,
            admin.FirstName,
            admin.LastName,
            admin.PhoneNumber,
            admin.ProfileImageUrl,
            admin.StaffCode,
            admin.Bio,
            admin.ClubAffiliation,
            admin.ActiveBranchName,
            admin.IsAvailableForOperations,
            "UTC",
            admin.CreatedAt,
            admin.LastLoginAt,
            Array.Empty<AccountClubMembershipDto>(),
            Array.Empty<SetupCustomFieldDto>(),
            admin.RowVersion
        );
    }
}
