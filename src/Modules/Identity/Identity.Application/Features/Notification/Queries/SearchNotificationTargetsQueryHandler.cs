using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Domain.Interfaces;

namespace Identity.Application.Features.Notification.Queries;

/// <summary>
/// Executes read operations to resolve the <see cref="SearchNotificationTargetsQuery"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class SearchNotificationTargetsQueryHandler
    : IRequestHandler<
        SearchNotificationTargetsQuery,
        Result<IReadOnlyList<NotificationTargetResult>>
    >
{
    private readonly IAdminRepository _adminRepo;
    private readonly IRoleRepository _roleRepo;
    private readonly IIdEncryptionService _idEncryption;

    /// <summary>
    /// Initializes a new instance of <see cref="SearchNotificationTargetsQueryHandler"/>.
    /// </summary>
    public SearchNotificationTargetsQueryHandler(
        IAdminRepository adminRepo,
        IRoleRepository roleRepo,
        IIdEncryptionService idEncryption
    )
    {
        _adminRepo = adminRepo;
        _roleRepo = roleRepo;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Searches admins and roles matching the query term and returns encrypted target identifiers.
    /// </summary>
    public async Task<Result<IReadOnlyList<NotificationTargetResult>>> Handle(
        SearchNotificationTargetsQuery request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.Search) || request.Search.Length < 2)
            return new List<NotificationTargetResult>();

        var results = new List<NotificationTargetResult>();

        // Search admins — IDs are encrypted
        var admins = await _adminRepo.SearchByUsernameAsync(request.Search, 5, ct);
        foreach (var admin in admins)
        {
            results.Add(
                new NotificationTargetResult(
                    _idEncryption.Encrypt(admin.Id),
                    admin.Username,
                    "Admin"
                )
            );
        }

        // Search roles — IDs are encrypted
        var roles = await _roleRepo.SearchByNameAsync(request.Search, 5, ct);
        foreach (var role in roles)
        {
            results.Add(
                new NotificationTargetResult(_idEncryption.Encrypt(role.Id), role.NameEn, "Role")
            );
        }

        return results;
    }
}
