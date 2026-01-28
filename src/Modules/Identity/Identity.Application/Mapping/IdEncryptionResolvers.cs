using AutoMapper;
using Core.Application.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Custom value resolver that encrypts Guid IDs to strings using IIdEncryptionService.
/// Use this for any entity-to-DTO mapping where the DTO needs an encrypted ID.
/// </summary>
public class IdEncryptionResolver<TSource> : IValueResolver<TSource, object, string>
    where TSource : class
{
    private readonly IIdEncryptionService _idEncryption;
    private readonly Func<TSource, Guid> _idSelector;

    public IdEncryptionResolver(IIdEncryptionService idEncryption, Func<TSource, Guid> idSelector)
    {
        _idEncryption = idEncryption;
        _idSelector = idSelector;
    }

    public string Resolve(
        TSource source,
        object destination,
        string destMember,
        ResolutionContext context
    )
    {
        var id = _idSelector(source);
        return _idEncryption.Encrypt(id);
    }
}

/// <summary>
/// Resolver for Admin.Id -> encrypted string
/// </summary>
public class AdminIdResolver : IValueResolver<Admin, object, string>
{
    private readonly IIdEncryptionService _idEncryption;

    public AdminIdResolver(IIdEncryptionService idEncryption)
    {
        _idEncryption = idEncryption;
    }

    public string Resolve(
        Admin source,
        object destination,
        string destMember,
        ResolutionContext context
    )
    {
        return _idEncryption.Encrypt(source.Id);
    }
}

/// <summary>
/// Resolver for User.Id -> encrypted string
/// </summary>
public class UserIdResolver : IValueResolver<User, object, string>
{
    private readonly IIdEncryptionService _idEncryption;

    public UserIdResolver(IIdEncryptionService idEncryption)
    {
        _idEncryption = idEncryption;
    }

    public string Resolve(
        User source,
        object destination,
        string destMember,
        ResolutionContext context
    )
    {
        return _idEncryption.Encrypt(source.Id);
    }
}

/// <summary>
/// Resolver for Role.Id -> encrypted string
/// </summary>
public class RoleIdResolver : IValueResolver<Role, object, string>
{
    private readonly IIdEncryptionService _idEncryption;

    public RoleIdResolver(IIdEncryptionService idEncryption)
    {
        _idEncryption = idEncryption;
    }

    public string Resolve(
        Role source,
        object destination,
        string destMember,
        ResolutionContext context
    )
    {
        return _idEncryption.Encrypt(source.Id);
    }
}

/// <summary>
/// Resolver for Tenant.Id -> encrypted string
/// </summary>
public class TenantIdResolver : IValueResolver<Tenant, object, string>
{
    private readonly IIdEncryptionService _idEncryption;

    public TenantIdResolver(IIdEncryptionService idEncryption)
    {
        _idEncryption = idEncryption;
    }

    public string Resolve(
        Tenant source,
        object destination,
        string destMember,
        ResolutionContext context
    )
    {
        return _idEncryption.Encrypt(source.Id);
    }
}

/// <summary>
/// Resolver for Permission.Id -> encrypted string
/// </summary>
public class PermissionIdResolver : IValueResolver<Permission, object, string>
{
    private readonly IIdEncryptionService _idEncryption;

    public PermissionIdResolver(IIdEncryptionService idEncryption)
    {
        _idEncryption = idEncryption;
    }

    public string Resolve(
        Permission source,
        object destination,
        string destMember,
        ResolutionContext context
    )
    {
        return _idEncryption.Encrypt(source.Id);
    }
}

/// <summary>
/// Resolver for nullable TenantId in Role -> encrypted string or null
/// </summary>
public class RoleTenantIdResolver : IValueResolver<Role, object, string?>
{
    private readonly IIdEncryptionService _idEncryption;

    public RoleTenantIdResolver(IIdEncryptionService idEncryption)
    {
        _idEncryption = idEncryption;
    }

    public string? Resolve(
        Role source,
        object destination,
        string? destMember,
        ResolutionContext context
    )
    {
        return source.TenantId.HasValue ? _idEncryption.Encrypt(source.TenantId.Value) : null;
    }
}

/// <summary>
/// Resolver for AdminRole.RoleId -> encrypted string
/// </summary>
public class AdminRoleIdResolver : IValueResolver<AdminRole, object, string>
{
    private readonly IIdEncryptionService _idEncryption;

    public AdminRoleIdResolver(IIdEncryptionService idEncryption)
    {
        _idEncryption = idEncryption;
    }

    public string Resolve(
        AdminRole source,
        object destination,
        string destMember,
        ResolutionContext context
    )
    {
        return _idEncryption.Encrypt(source.RoleId);
    }
}

/// <summary>
/// Resolver for AdminRole.TenantId -> encrypted string or null
/// </summary>
public class AdminRoleTenantIdResolver : IValueResolver<AdminRole, object, string?>
{
    private readonly IIdEncryptionService _idEncryption;

    public AdminRoleTenantIdResolver(IIdEncryptionService idEncryption)
    {
        _idEncryption = idEncryption;
    }

    public string? Resolve(
        AdminRole source,
        object destination,
        string? destMember,
        ResolutionContext context
    )
    {
        return source.TenantId.HasValue ? _idEncryption.Encrypt(source.TenantId.Value) : null;
    }
}

/// <summary>
/// Resolver for Tenant.ParentTenantId -> encrypted string or null
/// </summary>
public class TenantParentIdResolver : IValueResolver<Tenant, object, string?>
{
    private readonly IIdEncryptionService _idEncryption;

    public TenantParentIdResolver(IIdEncryptionService idEncryption)
    {
        _idEncryption = idEncryption;
    }

    public string? Resolve(
        Tenant source,
        object destination,
        string? destMember,
        ResolutionContext context
    )
    {
        return source.ParentTenantId.HasValue
            ? _idEncryption.Encrypt(source.ParentTenantId.Value)
            : null;
    }
}

/// <summary>
/// Resolver for RolePermission.PermissionId -> encrypted string
/// </summary>
public class RolePermissionIdResolver : IValueResolver<RolePermission, object, string>
{
    private readonly IIdEncryptionService _idEncryption;

    public RolePermissionIdResolver(IIdEncryptionService idEncryption)
    {
        _idEncryption = idEncryption;
    }

    public string Resolve(
        RolePermission source,
        object destination,
        string destMember,
        ResolutionContext context
    )
    {
        return _idEncryption.Encrypt(source.PermissionId);
    }
}
