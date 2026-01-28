using AutoMapper;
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
    private readonly IMapper _mapper;

    public GetTenantsQueryHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<TenantListResponse>>> Handle(
        GetTenantsQuery request,
        CancellationToken ct
    )
    {
        Guid? parentId = null;
        if (!string.IsNullOrEmpty(request.ParentTenantId))
        {
            parentId = _idEncryption.Decrypt(request.ParentTenantId);
        }

        var (items, totalCount) = await _tenantRepository.GetPagedAsync(
            request.Page,
            request.PageSize,
            parentId,
            request.Search,
            ct
        );

        var dtos = _mapper.Map<List<TenantListResponse>>(items);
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
    private readonly IMapper _mapper;

    public GetTenantByIdQueryHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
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

        return _mapper.Map<TenantResponse>(tenant);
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
    private readonly IMapper _mapper;

    public GetTenantHierarchyQueryHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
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

        return _mapper.Map<TenantTreeNode>(tenant) with
        {
            Children = children,
        };
    }
}
