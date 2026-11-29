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
/// Handler for UpdateAdminCommand
/// </summary>
public sealed class UpdateAdminCommandHandler : IRequestHandler<UpdateAdminCommand, Result>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly ILocalizer _l;
    private readonly IAuditService? _auditService;
    private readonly IAdminPermissionCache? _permissionCache;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateAdminCommandHandler"/>.
    /// </summary>
    public UpdateAdminCommandHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        ILocalizer localizer,
        IAuditService? auditService = null,
        IAdminPermissionCache? permissionCache = null
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _l = localizer;
        _auditService = auditService;
        _permissionCache = permissionCache;
    }

    /// <summary>
    /// Updates profile fields and activation state for an existing administrator.
    /// </summary>
    public async Task<Result> Handle(UpdateAdminCommand request, CancellationToken ct)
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

        var admin = await _adminRepository.GetWithRolesAsync(id, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Validate Data Scope BEFORE RowVersion to prevent cross-tenant 409 existence oracles.
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.update",
            ct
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

        if (
            request.IsActive == false
            && (admin.IsProtected || admin.IsLastSuperAdminInTenant)
        )
        {
            if (_auditService is not null)
            {
                await _auditService.LogSecurityEventAsync(
                    AuditEventTypes.GuardianAdminDeactivateBlocked,
                    System.Text.Json.JsonSerializer.Serialize(
                        new { AdminId = id, Username = admin.Username }
                    ),
                    ct
                );
            }

            return Error.Forbidden(
                ErrorCodes.AdminProtected,
                _l["admin.cannotDeactivateProtected"]
            );
        }

        var wasActive = admin.IsActive;
        var username = admin.Username;

        if (request.FirstName != null)
            admin.FirstName = request.FirstName;

        if (request.LastName != null)
            admin.LastName = request.LastName;

        if (request.PhoneNumber != null)
            admin.PhoneNumber = request.PhoneNumber;

        if (request.Email != null)
            admin.Email = request.Email;

        if (request.Notes != null)
            admin.Notes = request.Notes;

        if (request.IsActive.HasValue)
            admin.IsActive = request.IsActive.Value;

        // GetWithRolesAsync's projection is .AsNoTracking() — the mutations above are on a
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
            await _unitOfWork.SaveChangesAsync(ct);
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

        if (request.IsActive.HasValue && wasActive != admin.IsActive)
        {
            if (!admin.IsActive)
            {
                _permissionCache?.InvalidateAdmin(id);
            }

            if (_auditService is not null)
            {
                await _auditService.LogSecurityEventAsync(
                    AuditEventTypes.AdminStatusChanged,
                    System.Text.Json.JsonSerializer.Serialize(
                        new
                        {
                            AdminId = id,
                            Username = username,
                            IsActive = admin.IsActive,
                        }
                    ),
                    ct
                );
            }
        }

        return Result.Success();
    }
}
