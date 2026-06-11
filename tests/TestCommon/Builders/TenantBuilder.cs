
using Identity.Domain.Entities;

namespace TestCommon.Builders;

/// <summary>
/// Fluent builder for creating Tenant test entities.
/// Usage: new TenantBuilder().WithName("Acme Corp").WithCode("ACME").Build()
/// </summary>
public class TenantBuilder
{
    private Guid _id = Guid.NewGuid();
    private string _name = "Test Tenant";
    private string _code = "TEST";
    private string? _description;
    private string? _address;
    private Guid? _parentTenantId;
    private int _hierarchyLevel;
    private string _hierarchyPath = "/";

    public TenantBuilder WithId(Guid id)
    {
        _id = id;
        return this;
    }

    public TenantBuilder WithName(string name)
    {
        _name = name;
        return this;
    }

    public TenantBuilder WithCode(string code)
    {
        _code = code;
        return this;
    }

    public TenantBuilder WithDescription(string desc)
    {
        _description = desc;
        return this;
    }

    public TenantBuilder WithAddress(string address)
    {
        _address = address;
        return this;
    }

    public TenantBuilder WithParent(Guid parentId, int level = 1)
    {
        _parentTenantId = parentId;
        _hierarchyLevel = level;
        _hierarchyPath = $"/{parentId}/";
        return this;
    }

    public TenantBuilder AtLevel(int level)
    {
        _hierarchyLevel = level;
        return this;
    }

    public Tenant Build()
    {
        return new Tenant
        {
            Id = _id,
            Name = _name,
            Code = _code,
            Description = _description,
            Address = _address,
            ParentTenantId = _parentTenantId,
            HierarchyLevel = _hierarchyLevel,
            HierarchyPath = _hierarchyPath,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };
    }
}
