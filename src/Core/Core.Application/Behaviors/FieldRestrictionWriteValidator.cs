using System.Collections;
using System.Reflection;
using Core.Application.Abstractions;

namespace Core.Application.Behaviors;

/// <summary>
/// Shared property-, alias-, and dictionary-key inspector for write-path field-level security (FLS).
/// Used both by <see cref="FieldRestrictionEnforcementBehavior{TRequest, TResponse}"/> and by direct
/// handler invocation guards so in-process calls cannot bypass command FLS rules.
/// </summary>
public static class FieldRestrictionWriteValidator
{
    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="request"/> carries any non-default
    /// property (including declared <see cref="RestrictableFieldAliasAttribute"/> names) or any
    /// <see cref="RestrictableFieldDictionaryAttribute"/> key present in
    /// <paramref name="restrictedFields"/>.
    /// </summary>
    public static bool HasRestrictedWriteViolation(
        object request,
        IReadOnlySet<string> restrictedFields
    )
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(restrictedFields);

        if (restrictedFields.Count == 0)
        {
            return false;
        }

        var requestType = request.GetType();
        var ctorParameters = requestType
            .GetConstructors(BindingFlags.Public | BindingFlags.Instance)
            .OrderByDescending(static c => c.GetParameters().Length)
            .FirstOrDefault()
            ?.GetParameters()
            .ToDictionary(static p => p.Name ?? string.Empty, StringComparer.OrdinalIgnoreCase);

        foreach (
            var property in requestType.GetProperties(BindingFlags.Public | BindingFlags.Instance)
        )
        {
            if (!property.CanRead)
            {
                continue;
            }

            ParameterInfo? matchingParam = null;
            ctorParameters?.TryGetValue(property.Name, out matchingParam);

            if (
                property.GetCustomAttribute<DeferRestrictedWriteCheckToHandlerAttribute>(true)
                    is not null
                || matchingParam?.GetCustomAttribute<DeferRestrictedWriteCheckToHandlerAttribute>(
                    true
                )
                    is not null
            )
            {
                continue;
            }

            var value = property.GetValue(request);

            if (
                property.GetCustomAttribute<RestrictableFieldDictionaryAttribute>(true) is not null
                || matchingParam?.GetCustomAttribute<RestrictableFieldDictionaryAttribute>(true)
                    is not null
            )
            {
                if (
                    value is IEnumerable entries
                    && ContainsRestrictedDictionaryKey(entries, restrictedFields)
                )
                {
                    return true;
                }

                continue;
            }

            var isRestrictedProperty =
                restrictedFields.Contains(property.Name)
                || property
                    .GetCustomAttributes<RestrictableFieldAliasAttribute>(true)
                    .SelectMany(static a => a.Aliases)
                    .Any(restrictedFields.Contains)
                || (
                    matchingParam
                        ?.GetCustomAttributes<RestrictableFieldAliasAttribute>(true)
                        .SelectMany(static a => a.Aliases)
                        .Any(restrictedFields.Contains)
                    ?? false
                );

            if (!isRestrictedProperty)
            {
                continue;
            }

            var defaultValue = property.PropertyType.IsValueType
                ? Activator.CreateInstance(property.PropertyType)
                : null;

            if (!Equals(value, defaultValue))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsRestrictedDictionaryKey(
        IEnumerable entries,
        IReadOnlySet<string> restrictedFields
    )
    {
        foreach (var entry in entries)
        {
            var key = entry switch
            {
                KeyValuePair<string, string> kv => kv.Key,
                KeyValuePair<string, object?> kvObj => kvObj.Key,
                DictionaryEntry de => de.Key?.ToString(),
                _ => null,
            };

            if (string.IsNullOrWhiteSpace(key))
            {
                continue;
            }

            var trimmed = key.Trim();
            if (
                restrictedFields.Contains(trimmed) || restrictedFields.Contains($"custom:{trimmed}")
            )
            {
                return true;
            }
        }

        return false;
    }
}
