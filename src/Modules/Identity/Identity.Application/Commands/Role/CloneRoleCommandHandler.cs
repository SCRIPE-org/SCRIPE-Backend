using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Executes the business operations for processing the <see cref="CloneRoleCommand"/> command.
/// Integrates with localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class CloneRoleCommandHandler : IRequestHandler<CloneRoleCommand, Result<Guid>>
{
    private readonly IRoleRepository _roleRepository;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="CloneRoleCommandHandler"/> class.
    /// </summary>
    public CloneRoleCommandHandler(
        IRoleRepository roleRepository,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _roleRepository = roleRepository;
        _currentUser = currentUser;
        _l = localizer;
    }

    /// <summary>
    /// Handles the clone role operation.
    /// </summary>
    public async Task<Result<Guid>> Handle(CloneRoleCommand request, CancellationToken ct)
    {
        // 1. Load source role with permissions
        var sourceRole = await _roleRepository.GetWithPermissionsAsync(request.SourceRoleId, ct);
        if (sourceRole == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));

        if (!_currentUser.HasPermissionForTenant("roles.create", sourceRole.TenantId))
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));

        // 2. Generate unique code
        var timestamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
        var newCode = $"{sourceRole.Code}_CLONE_{timestamp}";

        // Ensure uniqueness (extremely unlikely collision, but belt-and-suspenders)
        if (await _roleRepository.CodeExistsAsync(newCode, ct: ct))
            newCode = $"{sourceRole.Code}_CLONE_{timestamp}_{Guid.NewGuid().ToString("N")[..6]}";

        // 3. Filter permissions — cloner only copies permissions they also have
        var clonerPermissions = _currentUser.Permissions.ToHashSet(
            StringComparer.OrdinalIgnoreCase
        );
        var isSystemProtected = _currentUser.IsSystemProtectedAdmin;

        var sourcePermissionIds = sourceRole
            .RolePermissions.Where(rp =>
                isSystemProtected
                || clonerPermissions.Contains($"{rp.Permission?.Resource}.{rp.Permission?.Action}")
            )
            .Select(rp => rp.PermissionId)
            .ToList();

        // 4. Create new role
        var newRole = new Identity.Domain.Entities.Role
        {
            Id = Guid.NewGuid(),
            NameEn = request.NameEn,
            NameAr = request.NameAr,
            Code = newCode,
            DescriptionEn = request.DescriptionEn ?? sourceRole.DescriptionEn,
            DescriptionAr = request.DescriptionAr ?? sourceRole.DescriptionAr,
            TenantId = sourceRole.TenantId, // Same tenant scope
            IsSystem = false,
            IsDeletable = true,
            IsPermissionLocked = false,
            IsTenantSuperAdmin = false,
            IsDefaultRole = false,
            Priority = sourceRole.Priority + 1,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };

        await _roleRepository.AddAsync(newRole, ct);

        // 5. Copy permissions
        if (sourcePermissionIds.Count > 0)
        {
            var rolePermissions = sourcePermissionIds.Select(pid => new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = newRole.Id,
                PermissionId = pid,
                IsActive = true,
            });

            await _roleRepository.AddPermissionsDirectAsync(rolePermissions, ct);
        }

        return newRole.Id;
    }
}
