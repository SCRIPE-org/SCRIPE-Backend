using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;

namespace Core.Application.Services;

/// <summary>
/// Enforces the target entity type's own read permission, then dispatches to whichever
/// <see cref="IEntityLookupProvider"/> declares it handles the key. Scoped — resolves the full set
/// of DI-registered providers fresh per request, same lifetime as the DbContexts they depend on.
///
/// Every early return here is a denial, not an empty page. See
/// <see cref="IEntityLookupRegistry"/> for why that asymmetry with
/// <see cref="IEntityExistenceRegistry"/> is deliberate.
/// </summary>
public sealed class EntityLookupRegistry : IEntityLookupRegistry
{
    private readonly IEnumerable<IEntityLookupProvider> _providers;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<EntityLookupRegistry> _logger;

    public EntityLookupRegistry(
        IEnumerable<IEntityLookupProvider> providers,
        IEntityTypeRegistry entityTypes,
        ICurrentUser currentUser,
        ILogger<EntityLookupRegistry> logger)
    {
        _providers = providers;
        _entityTypes = entityTypes;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<Result<PagedResult<EntityLookupItem>>> SearchAsync(
        EntityLookupRequest request, CancellationToken ct)
    {
        // Registered, permitted, provider-backed -- the identical three gates ResolveAsync runs,
        // shared through ResolveGates rather than duplicated, so the paged path and the single-row
        // path cannot end up enforcing different things. The one behavioural change from the
        // hand-inlined version this replaced: an unregistered key now reports
        // ErrorCodes.UnknownEntityType rather than the generic ErrorCodes.NotFound, so a caller can
        // tell "no such entity type in this deployment" from "no such row", which is precisely the
        // distinction ResolveAsync's contract turns on.
        var (entityType, provider, failure) = ResolveGates(request.EntityTypeKey);
        if (failure is not null)
        {
            return Result.Failure<PagedResult<EntityLookupItem>>(failure);
        }

        // Tenant scoping and soft-delete filtering are NOT applied here. They are applied inside the
        // provider, by the owning module's own repository, which is the only place that can get them
        // right for that module's data. See IEntityLookupProvider.
        var page = await provider!.SearchAsync(request with { EntityTypeKey = entityType!.Key }, ct);
        return Result.Success(page);
    }

    /// <summary>
    /// The single-row companion to <see cref="SearchAsync"/>, and deliberately built by REUSING its
    /// first three gates verbatim through <see cref="ResolveGates"/> rather than by re-listing them
    /// here. Two hand-written copies of a four-step authorization sequence is exactly how a
    /// "display-only" path ends up one check short of the path it mirrors -- and the check it would
    /// be short of is the permission one, because that is the one whose absence still returns
    /// plausible-looking data.
    ///
    /// <para>
    /// The fourth gate is the provider's own repository, which applies the tenant and soft-delete
    /// filters. A null from the provider therefore means deleted, soft-deleted, or another tenant's,
    /// and this method reports all three as one <see cref="ErrorCodes.NotFound"/> -- see
    /// <see cref="IEntityLookupRegistry.ResolveAsync"/> for why that merge is the one that has to
    /// hold while the other reasons stay distinguishable.
    /// </para>
    /// </summary>
    public async Task<Result<EntityLookupItem>> ResolveAsync(
        string entityTypeKey, Guid entityId, CancellationToken ct)
    {
        if (entityId == Guid.Empty)
        {
            return Result.Failure<EntityLookupItem>(
                Error.Validation(ErrorCodes.Required, "A record id is required."));
        }

        var (entityType, provider, failure) = ResolveGates(entityTypeKey);
        if (failure is not null)
        {
            return Result.Failure<EntityLookupItem>(failure);
        }

        var item = await provider!.ResolveAsync(entityType!.Key, entityId, ct);

        // Deleted, soft-deleted, and another tenant's row are ONE answer here, on purpose. The
        // provider read through its own tenant-filtered repository, so it cannot tell them apart
        // either -- and if it could, reporting the difference would let a caller test whether a
        // given id exists in a tenant they cannot see.
        return item is null
            ? Result.Failure<EntityLookupItem>(Error.NotFound(
                ErrorCodes.NotFound, $"No '{entityType.Key}' record was found for this reference."))
            : Result.Success(item);
    }

    /// <summary>
    /// The registered / permitted / provider-backed sequence, in that order, shared by
    /// <see cref="SearchAsync"/> and <see cref="ResolveAsync"/> so the two cannot drift apart.
    /// Returns the resolved entity type and provider on success, or the <see cref="Error"/> that
    /// denied it. Ordered cheapest-first, so a caller without the permission never causes the
    /// provider set to be scanned, let alone a database read.
    /// </summary>
    private (EntityTypeItem? EntityType, IEntityLookupProvider? Provider, Error? Failure) ResolveGates(
        string entityTypeKey)
    {
        if (string.IsNullOrWhiteSpace(entityTypeKey))
        {
            return (null, null, Error.Validation(ErrorCodes.Required, "An entity type key is required."));
        }

        // 1. Registered? An unregistered key has no known permission resource, so there is no
        //    permission to check and nothing safe to fall back to.
        var entityType = _entityTypes.Get(entityTypeKey);
        if (entityType is null)
        {
            return (null, null, Error.NotFound(
                ErrorCodes.UnknownEntityType, $"Entity type '{entityTypeKey}' is not registered."));
        }

        // 2. Permitted? This is the whole point of routing a picker through here: the caller is held
        //    to the TARGET's permission, not to the calling module's. Someone who may administer
        //    custom fields does not thereby get to enumerate staff -- nor to read one staff member's
        //    name through a reference they happen to hold.
        var permission = $"{entityType.PermissionResource}.view";
        if (!_currentUser.HasPermission(permission))
        {
            // Logged, because a picker being denied is far more likely a mis-provisioned role than
            // an attack, and the admin's report will be "the dropdown is empty".
            _logger.LogInformation(
                "Entity lookup denied for {EntityTypeKey}: caller lacks {Permission}.",
                entityType.Key, permission);

            return (entityType, null, Error.Forbidden(
                ErrorCodes.Forbidden, $"Permission '{permission}' is required."));
        }

        // 3. Backed by a live provider? In split-deployment mode the owning module may not be
        //    composed into this host at all. That is a dependency failure, not "no results" --
        //    reporting an empty page here would tell the admin their staff list is empty.
        var provider = Resolve(entityType.Key);
        if (provider is null)
        {
            _logger.LogWarning(
                "Entity type {EntityTypeKey} is registered but no IEntityLookupProvider handles it. " +
                "The owning module ({OwningModule}) is either not composed into this host or has not " +
                "registered a provider.",
                entityType.Key, entityType.OwningModule);

            return (entityType, null, Error.Problem(
                ErrorCodes.ModuleDependencyUnavailable,
                $"Lookup for '{entityType.Key}' is unavailable because the owning module " +
                $"({entityType.OwningModule}) is not available."));
        }

        return (entityType, provider, null);
    }

    public IReadOnlyList<EntityTypeItem> GetAvailableTypes()
    {
        return _entityTypes.GetAll()
            .Where(t => Resolve(t.Key) is not null)
            .Where(t => _currentUser.HasPermission($"{t.PermissionResource}.view"))
            .ToList();
    }

    private IEntityLookupProvider? Resolve(string entityTypeKey) =>
        _providers.FirstOrDefault(p =>
            p.HandledKeys.Contains(entityTypeKey, StringComparer.OrdinalIgnoreCase));
}
