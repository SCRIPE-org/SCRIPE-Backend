using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;


// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// TOGGLE SAFE MODE (system admin only)
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

public sealed class ToggleSafeModeCommandHandler
    : ICommandHandler<ToggleSafeModeCommand>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICustomizationRepository _customizationRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public ToggleSafeModeCommandHandler(
        ITenantRepository tenantRepository,
        ICustomizationRepository customizationRepo,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _tenantRepository = tenantRepository;
        _customizationRepo = customizationRepo;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(ToggleSafeModeCommand request, CancellationToken ct)
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l["entity.invalidId", new { entity = _l.Entity("tenant") }]);

        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ["Settings"], ct);
        if (tenant == null || tenant.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));

        var settings = tenant.Settings ?? new TenantSettings { TenantId = tenantId };
        settings.IsSafeMode = request.Enable;

        // Audit log for safe mode toggle
        await _customizationRepo.AddAuditLogAsync(new SettingsAuditLog
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ChangedByAdminId = _currentUser.Id!.Value,
            ChangeType = request.Enable ? "safe-mode-on" : "safe-mode-off",
            PreviousValueJson = null,
            NewValueJson = null,
            VersionNumber = settings.SettingsVersion,
            ChangedAt = DateTime.UtcNow
        }, ct);

        tenant.Settings = settings;
        _tenantRepository.Update(tenant);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
