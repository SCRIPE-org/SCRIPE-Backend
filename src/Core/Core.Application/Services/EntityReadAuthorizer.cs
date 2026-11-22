using Core.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Core.Application.Services;

/// <summary>
/// Composes the three things that already exist into the single-record read decision described on
/// <see cref="IEntityReadAuthorizer"/>. Scoped, because the existence registry it delegates to needs
/// a live per-request DbContext.
///
/// <para>
/// Every path through this class returns false unless all three checks pass, and the checks are
/// ordered cheapest-first so an unpermitted caller never causes a database read.
/// </para>
/// </summary>
public sealed class EntityReadAuthorizer : IEntityReadAuthorizer
{
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly IEntityExistenceRegistry _existence;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<EntityReadAuthorizer> _logger;

    public EntityReadAuthorizer(
        IEntityTypeRegistry entityTypes,
        IEntityExistenceRegistry existence,
        ICurrentUser currentUser,
        ILogger<EntityReadAuthorizer> logger
    )
    {
        _entityTypes = entityTypes;
        _existence = existence;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<bool> CanReadAsync(
        string entityTypeKey,
        Guid entityId,
        CancellationToken ct = default
    )
    {
        var reason = await ExplainAsync(entityTypeKey, entityId, ct);

        if (reason is EntityReadDenialReason.Allowed)
        {
            return true;
        }

        // Logged at the level the reason deserves, not uniformly. A missing checker is a composition
        // bug an operator has to fix; a missing permission is ordinary and expected.
        if (reason is EntityReadDenialReason.NoCheckerRegistered)
        {
            _logger.LogWarning(
                "Read authorization for {EntityTypeKey} denied because no module in this deployment "
                    + "can resolve that entity type. The owning module is registered in the shared "
                    + "catalog but is not composed into this host.",
                entityTypeKey
            );
        }
        else
        {
            _logger.LogDebug(
                "Read authorization denied for {EntityTypeKey}: {Reason}.",
                entityTypeKey,
                reason
            );
        }

        return false;
    }

    public async Task<EntityReadDenialReason> ExplainAsync(
        string entityTypeKey,
        Guid entityId,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(entityTypeKey) || entityId == Guid.Empty)
        {
            return EntityReadDenialReason.UnknownEntityType;
        }

        // 1. Registered? An unregistered key has no permission resource, so there is nothing to check
        //    against and nothing safe to assume.
        var entityType = _entityTypes.Get(entityTypeKey);
        if (entityType is null)
        {
            return EntityReadDenialReason.UnknownEntityType;
        }

        // 2. Permitted? The caller is held to the TARGET entity type's permission, never to the
        //    permission of whatever module happens to hold the reference. Checked before any query,
        //    so a denied caller costs no database round trip.
        if (!_currentUser.HasPermission($"{entityType.PermissionResource}.view"))
        {
            return EntityReadDenialReason.MissingPermission;
        }

        // 3. Resolvable? Distinguishing "no checker" from "no row" is why IEntityExistenceRegistry
        //    grew CanAnswerFor: ExistsAsync returns false for both, which is the right ANSWER but
        //    useless as a diagnosis. Both still deny.
        if (!_existence.CanAnswerFor(entityTypeKey))
        {
            return EntityReadDenialReason.NoCheckerRegistered;
        }

        // tenantId is passed as null deliberately. Each module's checker reads through its own
        // DbContext, where the ambient tenant filter already restricts rows to the caller's tenant --
        // the same filter that makes the owning module's own list endpoint tenant-safe. Supplying a
        // tenant here would either duplicate that or, worse, let a caller name one.
        var exists = await _existence.ExistsAsync(entityTypeKey, entityId, tenantId: null, ct);

        return exists
            ? EntityReadDenialReason.Allowed
            : EntityReadDenialReason.NotFoundOrForeignTenant;
    }
}
