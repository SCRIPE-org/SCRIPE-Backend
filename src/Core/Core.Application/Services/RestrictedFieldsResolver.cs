using Core.Application.Abstractions;

namespace Core.Application.Services;

/// <summary>
/// Implementation that extracts restricted fields from current user's cached permission data.
///
/// Relocated verbatim from <c>API.Filters.RestrictedFieldsResolver</c> (Host/API) into
/// Core.Application so it can be consumed by both the read-side authorization filter (still in
/// Host/API) and the write-side <see cref="Core.Application.Behaviors.FieldRestrictionEnforcementBehavior{TRequest,TResponse}"/>
/// pipeline behavior. Logic is unchanged from the original -- only the namespace moved.
/// </summary>
public class RestrictedFieldsResolver : IRestrictedFieldsResolver
{
    private readonly ICurrentUser _currentUser;

    public RestrictedFieldsResolver(ICurrentUser currentUser)
    {
        _currentUser = currentUser;
    }

    public Task<HashSet<string>> GetRestrictedFieldsAsync(
        string resource,
        CancellationToken ct = default
    )
    {
        var restrictedFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // System protected admin has no restrictions
        if (_currentUser.IsSystemProtectedAdmin)
        {
            return Task.FromResult(restrictedFields);
        }

        // Get restricted fields from server-side cache (ICurrentUser.RestrictedFields)
        // This was previously read from JWT claims, which no longer contain this data.
        var allRestricted = _currentUser.RestrictedFields;
        if (allRestricted.TryGetValue(resource, out var fields))
        {
            foreach (var field in fields)
            {
                restrictedFields.Add(field);
            }
        }
        else if (!string.IsNullOrWhiteSpace(resource))
        {
            foreach (var kv in allRestricted)
            {
                if (!string.Equals(kv.Key, resource, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                foreach (var field in kv.Value)
                {
                    restrictedFields.Add(field);
                }
            }
        }

        return Task.FromResult(restrictedFields);
    }
}
