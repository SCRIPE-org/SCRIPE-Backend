using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.User;

public sealed class BulkUpdateUsersStatusCommandHandler : ICommandHandler<BulkUpdateUsersStatusCommand, int>
{
    private readonly IUserRepository _userRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly ICurrentUser _currentUser;

    public BulkUpdateUsersStatusCommandHandler(
        IUserRepository userRepository,
        IAdminRepository adminRepository,
        ITenantRepository tenantRepository,
        ICurrentUser currentUser
    )
    {
        _userRepository = userRepository;
        _adminRepository = adminRepository;
        _tenantRepository = tenantRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<int>> Handle(BulkUpdateUsersStatusCommand request, CancellationToken ct)
    {
        // 1. Get Current Admin ID
        if (_currentUser.Id == null)
            return Result.Failure<int>(Error.Unauthorized("Not authenticated"));

        var adminId = _currentUser.Id.Value;
        var admin = await _adminRepository.GetWithRolesAsync(adminId, ct);

        if (admin == null)
            return Result.Failure<int>(Error.Unauthorized("Admin not found"));

        // 2. Check Permissions / Scoping
        IEnumerable<Guid>? allowedTenantIds = null;

        var isGlobal = admin.AdminRoles.Any(ar => ar.TenantId == null);
        
        if (!isGlobal)
        {
            var explicitlyAssignedTenantIds = admin.AdminRoles
                .Where(ar => ar.TenantId.HasValue)
                .Select(ar => ar.TenantId!.Value)
                .Distinct()
                .ToList();

            var allAllowedTenants = new HashSet<Guid>();

            foreach (var tenantId in explicitlyAssignedTenantIds)
            {
                allAllowedTenants.Add(tenantId);
                var subtree = await _tenantRepository.GetSubtreeAsync(tenantId, ct);
                foreach (var t in subtree)
                {
                    allAllowedTenants.Add(t.Id);
                }
            }

            allowedTenantIds = allAllowedTenants;
        }

        var count = await _userRepository.BulkUpdateStatusAsync(
            request.Ids,
            request.IsActive,
            allowedTenantIds,
            request.Search,
            request.CurrentStatus,
            ct
        );

        return count;
    }
}
