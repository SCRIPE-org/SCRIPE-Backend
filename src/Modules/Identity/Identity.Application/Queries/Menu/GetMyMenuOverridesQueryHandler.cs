using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Menu;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

public sealed class GetMyMenuOverridesQueryHandler
    : IQueryHandler<GetMyMenuOverridesQuery, IReadOnlyList<MenuOverrideDto>>
{
    private readonly ITenantMenuOverrideRepository _overrideRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly ICurrentUser _currentUser;

    public GetMyMenuOverridesQueryHandler(
        ITenantMenuOverrideRepository overrideRepository,
        ITenantRepository tenantRepository,
        ICurrentUser currentUser
    )
    {
        _overrideRepository = overrideRepository;
        _tenantRepository = tenantRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<MenuOverrideDto>>> Handle(
        GetMyMenuOverridesQuery request,
        CancellationToken ct
    )
    {
        var adminTenantId = _currentUser.TenantId;

        // Get ancestor tenant IDs for TenantAndChildren scope resolution
        var ancestorTenantIds = new List<Guid>();
        if (adminTenantId.HasValue)
        {
            var ancestors = await _tenantRepository.GetHierarchyAsync(adminTenantId.Value, ct);
            ancestorTenantIds = ancestors
                .Select(t => t.Id)
                .Where(id => id != adminTenantId.Value)
                .ToList();
        }

        var overrides = await _overrideRepository.GetResolvedOverridesAsync(
            _currentUser.Id,
            adminTenantId,
            ancestorTenantIds,
            ct
        );

        var dtos = overrides
            .Select(o => new MenuOverrideDto(
                o.Id,
                o.MenuItemId,
                o.Scope.ToString(),
                o.NameEnOverride,
                o.NameArOverride,
                o.OrderOverride,
                o.ParentMenuItemIdOverride,
                o.IsHidden,
                o.CreatedAt
            ))
            .ToList();

        return dtos;
    }
}
