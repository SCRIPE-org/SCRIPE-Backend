using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Mapping;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Identity module ID resolvers - inherit from Core base classes.
/// Each resolver specifies which property to encrypt for its entity.
/// </summary>
// ============ ADMIN ============
public class AdminIdResolver : BaseIdResolver<Admin>
{
    public AdminIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string Resolve(Admin src, object dest, string member, ResolutionContext ctx) =>
        EncryptId(src.Id);
}

public class AdminTenantIdResolver : BaseNullableIdResolver<Admin>
{
    public AdminTenantIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string? Resolve(Admin src, object dest, string? member, ResolutionContext ctx) =>
        EncryptNullableId(src.TenantId);
}

// ============ USER ============
public class UserIdResolver : BaseIdResolver<User>
{
    public UserIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string Resolve(User src, object dest, string member, ResolutionContext ctx) =>
        EncryptId(src.Id);
}

// ============ ROLE ============
public class RoleIdResolver : BaseIdResolver<Role>
{
    public RoleIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string Resolve(Role src, object dest, string member, ResolutionContext ctx) =>
        EncryptId(src.Id);
}

public class RoleTenantIdResolver : BaseNullableIdResolver<Role>
{
    public RoleTenantIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string? Resolve(Role src, object dest, string? member, ResolutionContext ctx) =>
        EncryptNullableId(src.TenantId);
}

// ============ PERMISSION ============
public class PermissionIdResolver : BaseIdResolver<Permission>
{
    public PermissionIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string Resolve(
        Permission src,
        object dest,
        string member,
        ResolutionContext ctx
    ) => EncryptId(src.Id);
}

// ============ TENANT ============
public class TenantIdResolver : BaseIdResolver<Tenant>
{
    public TenantIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string Resolve(Tenant src, object dest, string member, ResolutionContext ctx) =>
        EncryptId(src.Id);
}

public class TenantParentIdResolver : BaseNullableIdResolver<Tenant>
{
    public TenantParentIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string? Resolve(
        Tenant src,
        object dest,
        string? member,
        ResolutionContext ctx
    ) => EncryptNullableId(src.ParentTenantId);
}

// ============ ADMIN ROLE (Join Entity) ============
public class AdminRoleIdResolver : BaseIdResolver<AdminRole>
{
    public AdminRoleIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string Resolve(
        AdminRole src,
        object dest,
        string member,
        ResolutionContext ctx
    ) => EncryptId(src.RoleId);
}

public class AdminRoleTenantIdResolver : BaseNullableIdResolver<AdminRole>
{
    public AdminRoleTenantIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string? Resolve(
        AdminRole src,
        object dest,
        string? member,
        ResolutionContext ctx
    ) => EncryptNullableId(src.TenantId);
}

// ============ ROLE PERMISSION (Join Entity) ============
public class RolePermissionIdResolver : BaseIdResolver<RolePermission>
{
    public RolePermissionIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string Resolve(
        RolePermission src,
        object dest,
        string member,
        ResolutionContext ctx
    ) => EncryptId(src.PermissionId);
}
