using Core.Application.Abstractions;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Services;

/// <summary>
/// Implements <see cref="ICustomFieldRequiredFieldsQuery"/> for Identity's restriction
/// mutation paths (Tier 1 ruling R6). A permission resource can back more than one
/// registered entity type in principle, so every matching entity type's active
/// definitions are checked, not just the first.
/// </summary>
public sealed class CustomFieldRequiredFieldsQueryService : ICustomFieldRequiredFieldsQuery
{
    private static readonly IReadOnlySet<string> Empty = new HashSet<string>(
        StringComparer.OrdinalIgnoreCase
    );

    private readonly IEntityTypeRegistry _entityTypes;
    private readonly ICustomFieldRepository _repository;

    public CustomFieldRequiredFieldsQueryService(
        IEntityTypeRegistry entityTypes,
        ICustomFieldRepository repository
    )
    {
        _entityTypes = entityTypes;
        _repository = repository;
    }

    public async Task<IReadOnlySet<string>> GetRequiredFieldKeysAsync(
        string permissionResource,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(permissionResource))
        {
            return Empty;
        }

        var entityTypeKeys = _entityTypes
            .GetAll()
            .Where(e =>
                string.Equals(
                    e.PermissionResource,
                    permissionResource,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            .Select(e => e.Key)
            .ToList();

        if (entityTypeKeys.Count == 0)
        {
            return Empty;
        }

        var required = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entityTypeKey in entityTypeKeys)
        {
            var definitions = await _repository.GetActiveByEntityTypeAsync(entityTypeKey, ct);
            foreach (var definition in definitions)
            {
                if (definition.IsRequired)
                {
                    required.Add(definition.Key);
                }
            }
        }

        return required;
    }
}
