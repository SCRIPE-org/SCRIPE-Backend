using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.CrossModule;

/// <summary>
/// Default <see cref="IUserReader"/>: delegates to <see cref="IUserRepository"/>,
/// which is already tenant-filtered at the DbContext level. The explicit
/// <c>user.TenantId != tenantId</c> check below is defense in depth — the loaded row's
/// tenant is verified rather than trusted as the only authorization, so a caller-supplied
/// <paramref name="tenantId"/>/<c>userId</c> mismatch can never appear valid even if the
/// ambient query filter were ever bypassed.
/// </summary>
public sealed class UserReader : IUserReader
{
    private readonly IUserRepository _repository;

    /// <summary>
    /// Initializes a new instance of <see cref="UserReader"/>.
    /// </summary>
    public UserReader(IUserRepository repository)
    {
        _repository = repository;
    }

    /// <inheritdoc />
    public async Task<Result<UserSummary>> GetByIdAsync(
        Guid tenantId,
        Guid userId,
        CancellationToken ct = default
    )
    {
        var user = await _repository.GetByIdAsync(userId, ct);

        // Identical outcome for "does not exist" and "exists in a different tenant" —
        // never let a foreign reference be distinguishable from an absent one.
        if (user is null || user.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, "The referenced user was not found.");
        }

        return new UserSummary(user.Id, tenantId, user.Username, user.Email);
    }
}
