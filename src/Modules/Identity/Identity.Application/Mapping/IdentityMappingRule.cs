using AstraFlow.Mapper;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Role;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Declared AstraFlow mapping rule for complex Identity entities, delegating projections
/// to compile-time source-generated <c>[AstraGenerateMapping]</c> mappers.
/// </summary>
public sealed class IdentityMappingRule : IDeclaredObjectMappingRule
{
    /// <summary>
    /// Explicit mapping pairs handled by this rule.
    /// Simple flat pairs are served by <see cref="IdentityConventionProfile"/>.
    /// </summary>
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<AdminRole, AdminRoleResponse>(),
        ObjectMappingPair.Create<Admin, AdminResponse>(),
        ObjectMappingPair.Create<Admin, AdminListResponse>(),
        ObjectMappingPair.Create<RolePermission, RolePermissionResponse>(),
        ObjectMappingPair.Create<Role, RoleResponse>(),
        ObjectMappingPair.Create<Tenant, TenantResponse>(),
        ObjectMappingPair.Create<Tenant, TenantListResponse>(),
        ObjectMappingPair.Create<Tenant, TenantTreeNode>(),
    ];

    private readonly SecureIdMapper _ids;

    /// <summary>
    /// Initializes a new instance of <see cref="IdentityMappingRule"/>.
    /// </summary>
    public IdentityMappingRule(SecureIdMapper ids)
    {
        _ids = ids;
    }

    /// <summary>
    /// Gets the declared source/destination pairs owned by this rule.
    /// </summary>
    public IReadOnlyCollection<ObjectMappingPair> DeclaredMappings => MappingPairs;

    /// <summary>
    /// Determines whether this rule handles mapping between <paramref name="sourceType"/> and <paramref name="destinationType"/>.
    /// </summary>
    public bool CanMap(Type sourceType, Type destinationType) =>
        MappingPairs.Any(pair =>
            pair.SourceType == sourceType && pair.DestinationType == destinationType
        );

    /// <summary>
    /// Maps an Identity domain entity to the requested destination DTO type.
    /// </summary>
    public object? Map(object? source, Type destinationType, IMapper mapper)
    {
        return source switch
        {
            AdminRole adminRole when destinationType == typeof(AdminRoleResponse) =>
                adminRole.ToResponse(_ids),
            Admin admin when destinationType == typeof(AdminResponse) =>
                admin.ToResponse(_ids, mapper),
            Admin admin when destinationType == typeof(AdminListResponse) =>
                admin.ToListResponse(_ids),
            RolePermission rolePermission when destinationType == typeof(RolePermissionResponse) =>
                rolePermission.ToResponse(_ids),
            Role role when destinationType == typeof(RoleResponse) =>
                role.ToResponse(_ids, mapper),
            Tenant tenant when destinationType == typeof(TenantResponse) =>
                tenant.ToResponse(_ids),
            Tenant tenant when destinationType == typeof(TenantListResponse) =>
                tenant.ToListResponse(_ids),
            Tenant tenant when destinationType == typeof(TenantTreeNode) =>
                tenant.ToTreeNode(_ids, mapper),
            _ => throw new InvalidOperationException(
                $"No Identity mapping from '{source?.GetType().FullName}' to '{destinationType.FullName}'."
            ),
        };
    }
}
