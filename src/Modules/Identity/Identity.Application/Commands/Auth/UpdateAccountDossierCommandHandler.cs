using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for UpdateAccountDossierCommand — self-service B2B profile & custom fields update.
/// </summary>
public sealed class UpdateAccountDossierCommandHandler
    : IRequestHandler<UpdateAccountDossierCommand, Result>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly IMemoryCache? _cache;
    private readonly ISetupAccountCustomFieldService? _customFieldService;
    private readonly INotificationService? _notificationService;

    public UpdateAccountDossierCommandHandler(
        IAdminRepository adminRepository,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer,
        IMemoryCache? cache = null,
        ISetupAccountCustomFieldService? customFieldService = null,
        INotificationService? notificationService = null
    )
    {
        _adminRepository = adminRepository;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
        _cache = cache;
        _customFieldService = customFieldService;
        _notificationService = notificationService;
    }

    public async Task<Result> Handle(UpdateAccountDossierCommand request, CancellationToken ct)
    {
        var admin = await _adminRepository.GetByIdAsync(request.AdminId, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        var changes = new List<string>();
        var identityChanged = false;

        if (
            !string.IsNullOrWhiteSpace(request.Email)
            && !string.Equals(request.Email, admin.Email, StringComparison.OrdinalIgnoreCase)
        )
        {
            changes.Add($"Email: '{admin.Email}' → '{request.Email.Trim()}'");
            admin.Email = request.Email.Trim();
            admin.IsAccountActivated = true;
            identityChanged = true;
        }

        if (
            !string.IsNullOrWhiteSpace(request.Username)
            && !string.Equals(request.Username, admin.Username, StringComparison.OrdinalIgnoreCase)
        )
        {
            changes.Add($"Username: '{admin.Username}' → '{request.Username.Trim()}'");
            admin.Username = request.Username.Trim();
            identityChanged = true;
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
                return cfResult;

            changes.Add("CustomFields updated");
        }

        if (changes.Count == 0)
        {
            return Result.Success();
        }

        await _unitOfWork.SaveChangesAsync(ct);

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

        return Result.Success();
    }
}
