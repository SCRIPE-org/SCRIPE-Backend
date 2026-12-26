using Core.Application.Abstractions;

namespace Core.Application.Services;

/// <summary>
/// Resolves server-cached restrictions for both response projection and command validation.
/// </summary>
public class RestrictedFieldsResolver(ICurrentUser currentUser) : IRestrictedFieldsResolver
{
    /// <inheritdoc />
    public Task<HashSet<string>> GetRestrictedFieldsAsync(
        string resource,
        CancellationToken ct = default
    ) => Task.FromResult(Resolve(currentUser, resource));

    /// <summary>
    /// Read the current permission snapshot without modifying cached grants. Only explicitly
    /// identified legacy field-policy keys are aliases. Permission grants remain distinct.
    /// </summary>
    public static HashSet<string> Resolve(ICurrentUser user, string resource)
    {
        var fields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (user.IsSystemProtectedAdmin || string.IsNullOrWhiteSpace(resource))
            return fields;

        var policies = user.RestrictedFields;
        if (policies.Count == 0)
            return fields;

        if (IsDsr(resource))
        {
            foreach (var entry in policies)
            {
                if (IsDsr(entry.Key))
                    fields.UnionWith(entry.Value);
            }

            // ReviewDsr stores the same text in the resolution and the status history.
            if (
                fields.Contains("Resolution")
                || fields.Contains("Notes")
                || fields.Contains("StatusHistory.Notes")
            )
            {
                fields.Add("Resolution");
                fields.Add("Notes");
            }
        }
        else if (IsInventory(resource))
        {
            foreach (var entry in policies)
            {
                if (IsInventory(entry.Key))
                    fields.UnionWith(entry.Value);
            }

            // The inventory edit DTO and the read model expose different names.
            IncludeBoth(fields, "Category", "DataCategory");
            IncludeBoth(fields, "IsErasable", "IsAnonymizedOnErasure");
            IncludeBoth(fields, "IsExportable", "IsIncludedInExport");
        }
        else if (policies.TryGetValue(resource, out var exact))
        {
            fields.UnionWith(exact);
        }
        else
        {
            foreach (var entry in policies)
            {
                if (string.Equals(entry.Key, resource, StringComparison.OrdinalIgnoreCase))
                    fields.UnionWith(entry.Value);
            }
        }

        return fields;
    }

    private static void IncludeBoth(HashSet<string> fields, string input, string output)
    {
        if (fields.Contains(input) || fields.Contains(output))
        {
            fields.Add(input);
            fields.Add(output);
        }
    }

    private static bool IsInventory(string key) =>
        string.Equals(key, "compliance_data_inventory", StringComparison.OrdinalIgnoreCase)
        || string.Equals(key, "compliancedatainventory", StringComparison.OrdinalIgnoreCase);

    private static bool IsDsr(string key) =>
        string.Equals(key, "compliance_dsr", StringComparison.OrdinalIgnoreCase)
        || string.Equals(key, "compliancedsr", StringComparison.OrdinalIgnoreCase);
}
