using Core.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Implementation of IUserInfoResolver that uses Identity's ICustomerAccountRepository
/// to resolve basic user information for cross-module consumers.
///
/// Uses AsNoTracking + Select projection for optimal read-only performance.
/// </summary>
public sealed class UserInfoResolver : IUserInfoResolver
{
    private readonly ICustomerAccountRepository _userRepo;

    /// <summary>
    /// Initializes a new instance of <see cref="UserInfoResolver"/>.
    /// </summary>
    public UserInfoResolver(ICustomerAccountRepository userRepo)
    {
        _userRepo = userRepo;
    }

    /// <inheritdoc />
    public async Task<UserBasicInfo?> GetByIdAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _userRepo.GetByIdAsync(userId, ct);
        if (user == null)
            return null;

        return new UserBasicInfo(
            Name: BuildDisplayName(user.FirstName, user.LastName, user.Username),
            Email: user.Email ?? string.Empty
        );
    }

    /// <inheritdoc />
    public async Task<Dictionary<Guid, UserBasicInfo>> GetByIdsAsync(
        IEnumerable<Guid> userIds,
        CancellationToken ct = default
    )
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0)
            return new Dictionary<Guid, UserBasicInfo>();

        var users = await _userRepo.FindAsync(u => ids.Contains(u.Id), ct);

        return users.ToDictionary(
            u => u.Id,
            u => new UserBasicInfo(
                Name: BuildDisplayName(u.FirstName, u.LastName, u.Username),
                Email: u.Email ?? string.Empty
            )
        );
    }

    /// <summary>
    /// Builds a human-readable display name from name components.
    /// Priority: "First Last" → "First" → "Username" → "Unknown"
    /// </summary>
    private static string BuildDisplayName(string? firstName, string? lastName, string? username)
    {
        if (!string.IsNullOrWhiteSpace(firstName) && !string.IsNullOrWhiteSpace(lastName))
            return $"{firstName} {lastName}";
        if (!string.IsNullOrWhiteSpace(firstName))
            return firstName;
        if (!string.IsNullOrWhiteSpace(username))
            return username;
        return "Unknown";
    }
}
