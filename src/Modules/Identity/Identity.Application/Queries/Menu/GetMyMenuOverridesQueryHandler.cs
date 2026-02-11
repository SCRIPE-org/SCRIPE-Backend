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
    private readonly ICurrentUser _currentUser;

    public GetMyMenuOverridesQueryHandler(
        ITenantMenuOverrideRepository overrideRepository,
        ICurrentUser currentUser
    )
    {
        _overrideRepository = overrideRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<MenuOverrideDto>>> Handle(
        GetMyMenuOverridesQuery request,
        CancellationToken ct
    )
    {
        var adminTenantId = _currentUser.TenantId;

        // Simple 2-level query: personal (User) + organization (Tenant)
        var overrides = await _overrideRepository.GetResolvedOverridesAsync(
            _currentUser.Id,
            adminTenantId,
            ct
        );

        var dtos = overrides
            .Select(o => new MenuOverrideDto(
                o.Id,
                o.MenuItemId,
                o.TenantId,
                o.AdminId,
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
