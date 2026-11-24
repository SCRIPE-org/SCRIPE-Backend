using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for SetAdminActiveCommand
/// </summary>
public sealed class SetAdminActiveCommandHandler : IRequestHandler<SetAdminActiveCommand, Result>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly IAuditService _auditService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="SetAdminActiveCommandHandler"/>.
    /// </summary>
    public SetAdminActiveCommandHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        IAuditService auditService,
        IAdminPermissionCache permissionCache,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _auditService = auditService;
        _permissionCache = permissionCache;
        _l = localizer;
    }

    /// <summary>
    /// Activates or deactivates an administrator account after validating scope and guardian rules.
    /// </summary>
    public async Task<Result> Handle(
        SetAdminActiveCommand request,
        CancellationToken cancellationToken
    )
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("admin") }]
            );
        }
        var id = idDecrypted.Value;

        var admin = await _adminRepository.GetWithRolesAsync(id, cancellationToken);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Validate Data Scope BEFORE RowVersion to prevent cross-tenant 409 existence oracles.
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.update",
            cancellationToken
        );
        if (!AdminMutationScopeGuard.CanMutateAccount(admin, accessibleTenantIds))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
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
                    ? "The administrator record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        // Guardian: Prevent deactivation of protected admins
        if (!request.IsActive && (admin.IsProtected || admin.IsLastSuperAdminInTenant))
        {
            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.GuardianAdminDeactivateBlocked,
                System.Text.Json.JsonSerializer.Serialize(
                    new { AdminId = id, Username = admin.Username }
                ),
                cancellationToken
            );
            return Error.Forbidden(
                ErrorCodes.AdminProtected,
                _l["admin.cannotDeactivateProtected"]
            );
        }

        admin.IsActive = request.IsActive;
        // GetWithRolesAsync's projection is .AsNoTracking() — the mutation above is on a
        // detached instance EF isn't watching. Without this, SaveChangesAsync silently no-ops.
        //
        // Tenant/AdminRoles were only needed for the scope/policy checks above — DbSet.Update()
        // walks the full entity graph and tries to re-attach them, but they're already tracked
        // elsewhere in this DbContext scope (confirmed live: caused ENTITY_OPERATION_CONFLICT
        // on Tenant). Clear them first so only the Admin row itself gets attached.
        admin.Tenant = null;
        admin.AdminRoles = [];
        _adminRepository.Update(admin);
        admin.AdvanceRowVersion();
        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The administrator record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        // Invalidate cache on deactivation so permissions are immediately revoked
        if (!request.IsActive)
        {
            _permissionCache.InvalidateAdmin(id);
        }

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.AdminStatusChanged,
            System.Text.Json.JsonSerializer.Serialize(
                new
                {
                    AdminId = id,
                    Username = admin.Username,
                    IsActive = request.IsActive,
                }
            ),
            cancellationToken
        );

        return Result.Success();
    }
}
