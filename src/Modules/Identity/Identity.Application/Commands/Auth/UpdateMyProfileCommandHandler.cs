using Identity.Application.Abstractions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for UpdateMyProfileCommand — self-service profile update.
/// Allows updating personal info (FirstName, LastName, PhoneNumber) and sports credentials/operational parameters.
/// Uses AdminId from JWT claims — no data scope check needed (admin is editing their own profile).
/// </summary>
public sealed class UpdateMyProfileCommandHandler : IRequestHandler<UpdateMyProfileCommand, Result>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly IMemoryCache? _cache;
    private readonly ISovereignAccountRepository? _sovereignRepository;

    public UpdateMyProfileCommandHandler(
        IAdminRepository adminRepository,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer,
        IMemoryCache? cache = null,
        ISovereignAccountRepository? sovereignRepository = null
    )
    {
        _adminRepository = adminRepository;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
        _cache = cache;
        _sovereignRepository = sovereignRepository;
    }

    public async Task<Result> Handle(UpdateMyProfileCommand request, CancellationToken ct)
    {
        var admin = await _adminRepository.GetByIdAsync(request.AdminId, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Track changes for audit
        var changes = new List<string>();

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
            changes.Add($"ClubAffiliation: '{admin.ClubAffiliation}' → '{request.ClubAffiliation}'");
            admin.ClubAffiliation = request.ClubAffiliation;
        }

        if (request.ActiveBranchName != null && request.ActiveBranchName != admin.ActiveBranchName)
        {
            changes.Add($"ActiveBranchName: '{admin.ActiveBranchName}' → '{request.ActiveBranchName}'");
            admin.ActiveBranchName = request.ActiveBranchName;
        }

        if (request.IsAvailableForOperations.HasValue && request.IsAvailableForOperations.Value != admin.IsAvailableForOperations)
        {
            changes.Add($"IsAvailableForOperations: {admin.IsAvailableForOperations} → {request.IsAvailableForOperations.Value}");
            admin.IsAvailableForOperations = request.IsAvailableForOperations.Value;
        }

        if (request.CoachingLicensesJson != null && request.CoachingLicensesJson != admin.CoachingLicensesJson)
        {
            changes.Add("CoachingLicenses updated");
            admin.CoachingLicensesJson = request.CoachingLicensesJson;
        }

        if (request.TacticalPhilosophyJson != null && request.TacticalPhilosophyJson != admin.TacticalPhilosophyJson)
        {
            changes.Add("TacticalPhilosophy updated");
            admin.TacticalPhilosophyJson = request.TacticalPhilosophyJson;
            if (_sovereignRepository is not null)
            {
                var pref = await _sovereignRepository.GetOrCreatePreferenceAsync(admin.Id, admin.TenantId, ct);
                pref.TacticalIdentityJson = request.TacticalPhilosophyJson;
            }
        }

        if (request.AdminSettingsJson != null && request.AdminSettingsJson != admin.AdminSettingsJson)
        {
            changes.Add("AdminSettings updated");
            admin.AdminSettingsJson = request.AdminSettingsJson;
        }

        if (changes.Count == 0)
        {
            return Result.Success(); // Nothing changed
        }

        await _unitOfWork.SaveChangesAsync(ct);

        _cache?.Remove($"admin:me:{request.AdminId}");

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.ProfileUpdated,
            System.Text.Json.JsonSerializer.Serialize(
                new { AdminId = request.AdminId, Changes = changes }
            ),
            ct
        );

        return Result.Success();
    }
}
