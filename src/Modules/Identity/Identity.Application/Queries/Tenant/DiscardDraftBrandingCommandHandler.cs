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
// DISCARD DRAFT
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

public sealed class DiscardDraftBrandingCommandHandler
    : ICommandHandler<DiscardDraftBrandingCommand>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICustomizationRepository _customizationRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public DiscardDraftBrandingCommandHandler(
        ITenantRepository tenantRepository,
        ICustomizationRepository customizationRepo,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _tenantRepository = tenantRepository;
        _customizationRepo = customizationRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result> Handle(DiscardDraftBrandingCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;

        // â”€â”€ System Admin â†’ discard system-level draft â”€â”€
        if (!tenantId.HasValue)
        {
            var sys = await _customizationRepo.GetSystemSettingsAsync(ct);
            if (sys != null)
            {
                sys.DraftBrandingJson = null;
                await _customizationRepo.UpsertSystemSettingsAsync(sys, ct);
                await _unitOfWork.SaveChangesAsync(ct);
            }
            return Result.Success();
        }

        var tenant = await _tenantRepository.GetByIdAsync(tenantId.Value, ["Settings"], ct);
        if (tenant?.Settings == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));

        // Audit log for discard
        await _customizationRepo.AddAuditLogAsync(new SettingsAuditLog
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            ChangedByAdminId = _currentUser.Id!.Value,
            ChangeType = "draft-discard",
            PreviousValueJson = tenant.Settings.DraftBrandingJson,
            NewValueJson = null,
            VersionNumber = tenant.Settings.SettingsVersion,
            ChangedAt = DateTime.UtcNow
        }, ct);

        tenant.Settings.DraftBrandingJson = null;
        tenant.Settings.DraftAuthPagesBrandingJson = null;
        tenant.Settings.DraftDashboardThemeJson = null;

        _tenantRepository.Update(tenant);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
