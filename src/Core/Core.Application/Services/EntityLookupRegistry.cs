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
        if (string.IsNullOrWhiteSpace(request.EntityTypeKey))
        {
            return Result.Failure<PagedResult<EntityLookupItem>>(
                Error.Validation(ErrorCodes.Required, "An entity type key is required."));
        }

        // 1. Registered? An unregistered key has no known permission resource, so there is no
        //    permission to check and nothing safe to fall back to.
        var entityType = _entityTypes.Get(request.EntityTypeKey);
        if (entityType is null)
        {
            return Result.Failure<PagedResult<EntityLookupItem>>(
                Error.NotFound(ErrorCodes.NotFound, $"Entity type '{request.EntityTypeKey}' is not registered."));
        }

        // 2. Permitted? This is the whole point of routing a picker through here: the caller is held
        //    to the TARGET's permission, not to the calling module's. Someone who may administer
        //    custom fields does not thereby get to enumerate staff.
        var permission = $"{entityType.PermissionResource}.view";
        if (!_currentUser.HasPermission(permission))
        {
            // Logged, because a picker being denied is far more likely a mis-provisioned role than
            // an attack, and the admin's report will be "the dropdown is empty".
            _logger.LogInformation(
                "Entity lookup denied for {EntityTypeKey}: caller lacks {Permission}.",
                entityType.Key, permission);

            return Result.Failure<PagedResult<EntityLookupItem>>(
                Error.Forbidden(ErrorCodes.Forbidden, $"Permission '{permission}' is required."));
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

            return Result.Failure<PagedResult<EntityLookupItem>>(
                Error.Problem(
                    ErrorCodes.ModuleDependencyUnavailable,
                    $"Lookup for '{entityType.Key}' is unavailable because the owning module " +
                    $"({entityType.OwningModule}) is not available."));
        }

        // Tenant scoping and soft-delete filtering are NOT applied here. They are applied inside the
        // provider, by the owning module's own repository, which is the only place that can get them
        // right for that module's data. See IEntityLookupProvider.
        var page = await provider.SearchAsync(request, ct);
        return Result.Success(page);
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
