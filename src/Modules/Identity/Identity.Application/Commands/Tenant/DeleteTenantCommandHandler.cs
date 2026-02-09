using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Handler for DeleteTenantCommand
/// Supports cascade soft delete of entire tenant hierarchy including Users, Admins, and Roles.
/// </summary>
public sealed class DeleteTenantCommandHandler : ICommandHandler<DeleteTenantCommand>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IUserRepository _userRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;

    public DeleteTenantCommandHandler(
        ITenantRepository tenantRepository,
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        IUserRepository userRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        IAuditService auditService,
        ICurrentUser currentUser
    )
    {
        _tenantRepository = tenantRepository;
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
        _userRepository = userRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _auditService = auditService;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(DeleteTenantCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid tenant ID");
        }

        var tenant = await _tenantRepository.GetByIdAsync(id, ["ChildTenants"], ct);
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound("Tenant not found");
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "tenants.delete",
            ct
        );
        if (accessibleTenantIds != null)
        {
            if (!accessibleTenantIds.Contains(tenant.Id))
            {
                return Error.NotFound("Tenant not found");
            }
        }

        var deletedBy = _currentUser.UserIdOrDefault;

        // Check if tenant has children
        if (tenant.ChildTenants?.Count > 0)
        {
            if (!request.CascadeChildren)
            {
                var childCount = await _tenantRepository.GetDescendantCountAsync(tenant.Id, ct);
                return Error.Validation(
                    $"Cannot delete tenant with {childCount} descendant(s). Set CascadeChildren=true to delete the entire hierarchy."
                );
            }

            // CASCADE DELETE: Get all descendant tenant IDs using HierarchyPath
            var descendantIds = await _tenantRepository.GetDescendantIdsAsync(tenant.Id, ct);
            var allTenantIds = new List<Guid> { tenant.Id };
            allTenantIds.AddRange(descendantIds);

            // Soft delete all users in these tenants
            var usersDeleted = await _userRepository.BulkSoftDeleteByTenantIdsAsync(
                allTenantIds,
                deletedBy,
                ct
            );

            // Soft delete all admins in these tenants
            var adminsDeleted = await _adminRepository.BulkSoftDeleteByTenantIdsAsync(
                allTenantIds,
                deletedBy,
                ct
            );

            // Soft delete all roles in these tenants
            var rolesDeleted = await _roleRepository.BulkSoftDeleteByTenantIdsAsync(
                allTenantIds,
                deletedBy,
                ct
            );

            // Soft delete all descendant tenants (bottom-up for integrity)
            foreach (var descendantId in descendantIds.Reverse())
            {
                var descendant = await _tenantRepository.GetByIdAsync(descendantId, ct);
                if (descendant != null && !descendant.IsDeleted)
                {
                    _tenantRepository.Delete(descendant);
                }
            }

            // Log aggregate audit entries for bulk operations
            await _auditService.LogEntityChangeAsync(
                AuditEventTypes.BulkTenantCascadeDelete,
                "Tenant",
                tenant.Id.ToString(),
                $"Cascade deleted tenant '{tenant.Name}' hierarchy: {descendantIds.Count} child tenants, {usersDeleted} users, {adminsDeleted} admins, {rolesDeleted} roles",
                null,
                null,
                ct
            );
        }

        // Finally delete the target tenant
        _tenantRepository.Delete(tenant);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
