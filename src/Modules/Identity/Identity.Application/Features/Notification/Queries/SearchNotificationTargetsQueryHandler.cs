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
    private readonly IUserRepository _userRepo;
    private readonly IRoleRepository _roleRepo;
    private readonly IIdEncryptionService _idEncryption;

    /// <summary>
    /// Initializes a new instance of <see cref="SearchNotificationTargetsQueryHandler"/>.
    /// </summary>
    public SearchNotificationTargetsQueryHandler(
        IUserRepository userRepo,
        IRoleRepository roleRepo,
        IIdEncryptionService idEncryption
    )
    {
        _userRepo = userRepo;
        _roleRepo = roleRepo;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Searches users and roles matching the query term and returns encrypted target identifiers.
    /// </summary>
    public async Task<Result<IReadOnlyList<NotificationTargetResult>>> Handle(
        SearchNotificationTargetsQuery request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.Search) || request.Search.Length < 2)
            return new List<NotificationTargetResult>();

        var results = new List<NotificationTargetResult>();

        // Search users — IDs are encrypted
        var users = await _userRepo.SearchByUsernameAsync(request.Search, 5, ct);
        foreach (var user in users)
        {
            results.Add(
                new NotificationTargetResult(
                    _idEncryption.Encrypt(user.Id),
                    user.Username,
                    "User"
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
