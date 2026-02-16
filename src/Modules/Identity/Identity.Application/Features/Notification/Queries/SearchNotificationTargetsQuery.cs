using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Domain.Interfaces;

namespace Identity.Application.Features.Notification.Queries;

// ═══════════════════════════════════════════════════════════
// DTOs
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Unified search result for notification target autocomplete.
/// Can represent an Admin or a Role.
/// </summary>
public sealed record NotificationTargetResult(
    string Id,
    string Name,
    string Type // "Admin" or "Role"
);

// ═══════════════════════════════════════════════════════════
// Query
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Search admins by username + roles by name for the notification sender autocomplete.
/// </summary>
public sealed record SearchNotificationTargetsQuery(string Search)
    : IQuery<IReadOnlyList<NotificationTargetResult>>;

// ═══════════════════════════════════════════════════════════
// Handler
// ═══════════════════════════════════════════════════════════

public sealed class SearchNotificationTargetsQueryHandler
    : IQueryHandler<SearchNotificationTargetsQuery, IReadOnlyList<NotificationTargetResult>>
{
    private readonly IAdminRepository _adminRepo;
    private readonly IRoleRepository _roleRepo;

    public SearchNotificationTargetsQueryHandler(
        IAdminRepository adminRepo,
        IRoleRepository roleRepo
    )
    {
        _adminRepo = adminRepo;
        _roleRepo = roleRepo;
    }

    public async Task<Result<IReadOnlyList<NotificationTargetResult>>> Handle(
        SearchNotificationTargetsQuery request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.Search) || request.Search.Length < 2)
            return new List<NotificationTargetResult>();

        var results = new List<NotificationTargetResult>();

        // Search admins
        var admins = await _adminRepo.SearchByUsernameAsync(request.Search, 5, ct);
        foreach (var admin in admins)
        {
            results.Add(new NotificationTargetResult(admin.Id.ToString(), admin.Username, "Admin"));
        }

        // Search roles
        var roles = await _roleRepo.SearchByNameAsync(request.Search, 5, ct);
        foreach (var role in roles)
        {
            results.Add(new NotificationTargetResult(role.Id.ToString(), role.NameEn, "Role"));
        }

        return results;
    }
}
