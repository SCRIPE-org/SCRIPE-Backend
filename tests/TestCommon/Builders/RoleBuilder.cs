
using Identity.Domain.Entities;

namespace TestCommon.Builders;

/// <summary>
/// Fluent builder for creating Role test entities.
/// Usage: new RoleBuilder().WithName("Manager", "مدير").InTenant(tenantId).Build()
/// </summary>
public class RoleBuilder
{
    private Guid _id = Guid.NewGuid();
    private string _nameEn = "Test Role";
    private string _nameAr = "دور تجريبي";
    private string _code = "TEST_ROLE";
    private string? _descriptionEn;
    private string? _descriptionAr;
    private Guid? _tenantId = Guid.NewGuid();
    private bool _isSystem;
    private bool _isDeletable = true;
    private bool _isPermissionLocked;
    private bool _isTenantSuperAdmin;
    private bool _isDefaultRole;
    private int _priority = 10;

    public RoleBuilder WithId(Guid id)
    {
        _id = id;
        return this;
    }

    public RoleBuilder WithName(string en, string ar)
    {
        _nameEn = en;
        _nameAr = ar;
        return this;
    }

    public RoleBuilder WithCode(string code)
    {
        _code = code;
        return this;
    }

    public RoleBuilder WithDescription(string en, string ar)
    {
        _descriptionEn = en;
        _descriptionAr = ar;
        return this;
    }

    public RoleBuilder InTenant(Guid tenantId)
    {
        _tenantId = tenantId;
        return this;
    }

    public RoleBuilder AsSystemRole()
    {
        _isSystem = true;
        _isDeletable = false;
        return this;
    }

    public RoleBuilder AsNonDeletable()
    {
        _isDeletable = false;
        return this;
    }

    public RoleBuilder WithLockedPermissions()
    {
        _isPermissionLocked = true;
        return this;
    }

    public RoleBuilder AsTenantSuperAdmin()
    {
        _isTenantSuperAdmin = true;
        _isPermissionLocked = true;
        return this;
    }

    public RoleBuilder AsDefaultRole()
    {
        _isDefaultRole = true;
        return this;
    }

    public RoleBuilder WithPriority(int priority)
    {
        _priority = priority;
        return this;
    }

    public RoleBuilder WithNoTenant()
    {
        _tenantId = null;
        return this;
    }

    public Role Build()
    {
        return new Role
        {
            Id = _id,
            NameEn = _nameEn,
            NameAr = _nameAr,
            Code = _code,
            DescriptionEn = _descriptionEn,
            DescriptionAr = _descriptionAr,
            TenantId = _tenantId,
            IsSystem = _isSystem,
            IsDeletable = _isDeletable,
            IsPermissionLocked = _isPermissionLocked,
            IsTenantSuperAdmin = _isTenantSuperAdmin,
            IsDefaultRole = _isDefaultRole,
            Priority = _priority,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };
    }
}
