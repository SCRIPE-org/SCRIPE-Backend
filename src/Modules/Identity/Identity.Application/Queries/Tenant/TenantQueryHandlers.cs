using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetTenantsQuery
/// </summary>
public sealed class GetTenantsQueryHandler
    : IQueryHandler<GetTenantsQuery, PagedResult<TenantListResponse>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;

    public GetTenantsQueryHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<TenantListResponse>>> Handle(
        GetTenantsQuery request,
        CancellationToken ct
    )
    {
        var tenants = await _tenantRepository.GetAllAsync(["ParentTenant"], ct);
        var query = tenants.AsQueryable().Where(t => !t.IsDeleted);

        // Filter by parent
        if (!string.IsNullOrEmpty(request.ParentTenantId))
        {
            var parentId = _idEncryption.Decrypt(request.ParentTenantId);
            query = query.Where(t => t.ParentTenantId == parentId);
        }

        // Search
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.ToLower();
            query = query.Where(t =>
                t.Name.ToLower().Contains(search) || t.Code.ToLower().Contains(search)
            );
        }

        var totalCount = query.Count();
        var items = query
            .OrderBy(t => t.HierarchyLevel)
            .ThenBy(t => t.Name)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToList();

        var dtos = items
            .Select(t => new TenantListResponse(
                _idEncryption.Encrypt(t.Id),
                t.Name,
                t.Code,
                t.ParentTenant?.Name,
                t.HierarchyLevel,
                t.IsActive
            ))
            .ToList();

        return new PagedResult<TenantListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}

/// <summary>
/// Handler for GetTenantByIdQuery
/// </summary>
public sealed class GetTenantByIdQueryHandler : IQueryHandler<GetTenantByIdQuery, TenantResponse>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;

    public GetTenantByIdQueryHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<TenantResponse>> Handle(
        GetTenantByIdQuery request,
        CancellationToken ct
    )
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid tenant ID");
        }

        var tenant = await _tenantRepository.GetByIdAsync(
            id,
            ["ParentTenant", "ChildTenants", "AdminRoles"],
            ct
        );
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound("Tenant not found");
        }

        return new TenantResponse(
            _idEncryption.Encrypt(tenant.Id),
            tenant.Name,
            tenant.Code,
            tenant.ParentTenantId.HasValue
                ? _idEncryption.Encrypt(tenant.ParentTenantId.Value)
                : null,
            tenant.ParentTenant?.Name,
            tenant.HierarchyLevel,
            tenant.Description,
            tenant.Address,
            tenant.IsActive,
            tenant.CreatedAt,
            tenant.ChildTenants?.Count ?? 0,
            tenant.AdminRoles?.Count ?? 0
        );
    }
}

/// <summary>
/// Handler for GetTenantHierarchyQuery
/// </summary>
public sealed class GetTenantHierarchyQueryHandler
    : IQueryHandler<GetTenantHierarchyQuery, List<TenantTreeNode>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;

    public GetTenantHierarchyQueryHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<List<TenantTreeNode>>> Handle(
        GetTenantHierarchyQuery request,
        CancellationToken ct
    )
    {
        var allTenants = await _tenantRepository.GetAllAsync(ct);
        var activeTenants = allTenants.Where(t => !t.IsDeleted && t.IsActive).ToList();

        Guid? rootId = null;
        if (!string.IsNullOrEmpty(request.RootTenantId))
        {
            rootId = _idEncryption.Decrypt(request.RootTenantId);
        }

        var rootTenants = activeTenants
            .Where(t => t.ParentTenantId == rootId)
            .OrderBy(t => t.Name)
            .ToList();

        return rootTenants.Select(t => BuildTreeNode(t, activeTenants)).ToList();
    }

    private TenantTreeNode BuildTreeNode(
        Identity.Domain.Entities.Tenant tenant,
        List<Identity.Domain.Entities.Tenant> allTenants
    )
    {
        var children = allTenants
            .Where(t => t.ParentTenantId == tenant.Id)
            .OrderBy(t => t.Name)
            .Select(t => BuildTreeNode(t, allTenants))
            .ToList();

        return new TenantTreeNode(
            _idEncryption.Encrypt(tenant.Id),
            tenant.Name,
            tenant.Code,
            tenant.HierarchyLevel,
            children
        );
    }
}
