using Core.Application.Abstractions;
using Identity.Application.DTOs.Role;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using MediatR;

namespace Identity.Application.Commands.Role;

public class BulkDeleteAllRolesCommandHandler(IRoleRepository repository, ICurrentUser currentUser)
    : IRequestHandler<BulkDeleteAllRolesCommand, int>
{
    public async Task<int> Handle(
        BulkDeleteAllRolesCommand request,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(request.Filter);

        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.Filter.TenantId))
        {
            if (!Guid.TryParse(request.Filter.TenantId, out var parsedTenantId))
                throw new ArgumentException("Invalid TenantId format.");
            tenantId = parsedTenantId;
        }

        var (items, _) = await repository.GetPagedAsync(
            page: 1,
            pageSize: int.MaxValue,
            tenantId: tenantId,
            search: request.Filter.Search,
            accessibleTenantIds: null,
            ct: cancellationToken,
            strictTenantFilter: !currentUser.IsSuperAdmin
        );

        // Filter out system roles, undeletable roles
        var ids = items.Where(r => r.IsDeletable && !r.IsSystem).Select(x => x.Id).ToList();
        if (ids.Count == 0)
            return 0;

        return await repository.BulkDeleteAsync(ids, cancellationToken);
    }
}
