using AstraFlow.Mapper;
using Identity.Application.DTOs;
using Identity.Application.DTOs.User;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.CustomerAccount;
using Identity.Application.DTOs.Permission;
using Identity.Application.DTOs.Role;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using CustomerAccountEntity = Identity.Domain.Entities.CustomerAccount;

namespace Identity.Application.Mapping;

/// <summary>
/// Declared AstraFlow mapping rule for Identity entities, delegating all projections
/// to compile-time source-generated <c>[AstraGenerateMapping]</c> mappers.
/// </summary>
public sealed class IdentityMappingRule : IDeclaredObjectMappingRule
{
    /// <summary>
    /// Explicit mapping pairs handled by this rule.
    /// </summary>
    private static readonly ObjectMappingPair[] MappingPairs =
    [
        ObjectMappingPair.Create<UserRole, UserRoleResponse>(),
        ObjectMappingPair.Create<UserPasskey, PasskeyListResponse>(),
        ObjectMappingPair.Create<global::Identity.Domain.Entities.User, UserResponse>(),
        ObjectMappingPair.Create<global::Identity.Domain.Entities.User, UserListResponse>(),
        ObjectMappingPair.Create<Permission, PermissionResponse>(),
        ObjectMappingPair.Create<Permission, PermissionListResponse>(),
        ObjectMappingPair.Create<RolePermission, RolePermissionResponse>(),
        ObjectMappingPair.Create<Role, RoleResponse>(),
        ObjectMappingPair.Create<Role, RoleListResponse>(),
        ObjectMappingPair.Create<Role, RoleListItemResponse>(),
        ObjectMappingPair.Create<Tenant, TenantResponse>(),
        ObjectMappingPair.Create<Tenant, TenantListResponse>(),
        ObjectMappingPair.Create<Tenant, TenantTreeNode>(),
        ObjectMappingPair.Create<CustomerAccountEntity, CustomerAccountListResponse>(),
        ObjectMappingPair.Create<CustomerAccountEntity, CustomerAccountResponse>(),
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
            UserRole adminRole when destinationType == typeof(UserRoleResponse) =>
                adminRole.ToResponse(_ids),
            UserPasskey adminPasskey when destinationType == typeof(PasskeyListResponse) =>
                adminPasskey.ToResponse(_ids),
            global::Identity.Domain.Entities.User admin when destinationType == typeof(UserResponse) => admin.ToResponse(
                _ids,
                mapper
            ),
            global::Identity.Domain.Entities.User admin when destinationType == typeof(UserListResponse) => admin.ToListResponse(
                _ids
            ),
            Permission permission when destinationType == typeof(PermissionResponse) =>
                permission.ToResponse(_ids),
            Permission permission when destinationType == typeof(PermissionListResponse) =>
                permission.ToListResponse(_ids),
            RolePermission rolePermission when destinationType == typeof(RolePermissionResponse) =>
                rolePermission.ToResponse(_ids),
            Role role when destinationType == typeof(RoleResponse) => role.ToResponse(_ids, mapper),
            Role role when destinationType == typeof(RoleListResponse) => role.ToListResponse(_ids),
            Role role when destinationType == typeof(RoleListItemResponse) =>
                role.ToListItemResponse(_ids),
            Tenant tenant when destinationType == typeof(TenantResponse) => tenant.ToResponse(_ids),
            Tenant tenant when destinationType == typeof(TenantListResponse) =>
                tenant.ToListResponse(_ids),
            Tenant tenant when destinationType == typeof(TenantTreeNode) => tenant.ToTreeNode(
                _ids,
                mapper
            ),
            CustomerAccountEntity user
                when destinationType == typeof(CustomerAccountListResponse) => user.ToListResponse(
                _ids
            ),
            CustomerAccountEntity user when destinationType == typeof(CustomerAccountResponse) =>
                user.ToResponse(_ids),
            _ => throw new InvalidOperationException(
                $"No Identity mapping from '{source?.GetType().FullName}' to '{destinationType.FullName}'."
            ),
        };
    }
}
