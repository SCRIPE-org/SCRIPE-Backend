using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Core.Domain.Events;

namespace Core.Application.Events;

/// <summary>
/// Default first-party allowlist for <c>OutboxMessages</c> type resolution. Rejects arbitrary CLR/gadget
/// types, generic type definitions, unreferenced dynamic assembly loads, and non-event types before
/// invoking JSON deserialization.
/// </summary>
public sealed class OutboxEventTypeAllowlist : IOutboxEventTypeAllowlist
{
    private static readonly string[] AllowedAssemblyPrefixes =
    [
        "Core.",
        "Integrations.",
        "Identity.",
        "Entitlements.",
        "Venue.",
        "Finance.",
        "CRM.",
        "Academy.",
        "Compliance.",
        "Marketplace.",
        "Plugins.",
        "CustomFields.",
        "WorkManagement.",
        "Analytics.",
        "Communication.",
        "Notifications.",
        "Media.",
        "Reporting.",
        "DataTransfer.",
        "Hrms.",
        "Booking.",
        "SportsCore.",
        "Audit.",
        "Subscription.",
        "Organizations.",
        "OrganizationCore.",
        "CatalogPricing.",
        "Contacts.",
    ];

    private static readonly string[] DisallowedAssemblyPrefixes =
    [
        "System.",
        "Microsoft.",
        "mscorlib",
        "netstandard",
        "Newtonsoft.",
        "AstraFlow",
        "xunit",
        "NSubstitute",
        "FluentValidation",
    ];

    private readonly ConcurrentDictionary<string, Type?> _resolutionCache = new(
        StringComparer.Ordinal
    );

    private readonly HashSet<string>? _explicitAllowedTypeKeys;

    /// <summary>
    /// Creates an allowlist permitting concrete non-generic events from already-loaded first-party
    /// SCRIPE assemblies.
    /// </summary>
    public OutboxEventTypeAllowlist() { }

    /// <summary>
    /// Creates a closed allowlist permitting only the explicitly enumerated concrete event types.
    /// </summary>
    public OutboxEventTypeAllowlist(IEnumerable<Type> explicitAllowedTypes)
    {
        ArgumentNullException.ThrowIfNull(explicitAllowedTypes);

        _explicitAllowedTypeKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var type in explicitAllowedTypes)
        {
            if (IsEligibleEventClrType(type) && !string.IsNullOrEmpty(type.FullName))
            {
                var asmName = type.Assembly.GetName().Name;
                if (!string.IsNullOrEmpty(asmName))
                {
                    _explicitAllowedTypeKeys.Add($"{type.FullName}|{asmName}");
                }
            }
        }
    }

    /// <inheritdoc />
    public bool TryResolveAllowedType(
        string? assemblyQualifiedTypeName,
        [NotNullWhen(true)] out Type? resolvedType
    )
    {
        if (string.IsNullOrWhiteSpace(assemblyQualifiedTypeName))
        {
            resolvedType = null;
            return false;
        }

        resolvedType = _resolutionCache.GetOrAdd(assemblyQualifiedTypeName, ResolveUncached);
        return resolvedType is not null;
    }

    private Type? ResolveUncached(string assemblyQualifiedTypeName)
    {
        // Reject bracketed generic arguments (`[[...]]`) to prevent nested gadget instantiation.
        if (
            assemblyQualifiedTypeName.Contains('[', StringComparison.Ordinal)
            || assemblyQualifiedTypeName.Contains(']', StringComparison.Ordinal)
        )
        {
            return null;
        }

        var commaIndex = assemblyQualifiedTypeName.IndexOf(',', StringComparison.Ordinal);
        if (commaIndex <= 0 || commaIndex >= assemblyQualifiedTypeName.Length - 1)
        {
            return null;
        }

        var typeName = assemblyQualifiedTypeName[..commaIndex].Trim();
        var assemblyRemainder = assemblyQualifiedTypeName[(commaIndex + 1)..];
        var nextComma = assemblyRemainder.IndexOf(',', StringComparison.Ordinal);
        var assemblySimpleName = (
            nextComma >= 0 ? assemblyRemainder[..nextComma] : assemblyRemainder
        ).Trim();

        if (
            string.IsNullOrEmpty(typeName)
            || string.IsNullOrEmpty(assemblySimpleName)
            || !IsAllowedAssemblyName(assemblySimpleName)
        )
        {
            return null;
        }

        Assembly? loadedAssembly = null;
        foreach (var candidate in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (
                string.Equals(
                    candidate.GetName().Name,
                    assemblySimpleName,
                    StringComparison.Ordinal
                )
            )
            {
                loadedAssembly = candidate;
                break;
            }
        }

        if (loadedAssembly is null)
        {
            return null;
        }

        var resolved = loadedAssembly.GetType(typeName, throwOnError: false, ignoreCase: false);
        if (!IsEligibleEventClrType(resolved))
        {
            return null;
        }

        if (_explicitAllowedTypeKeys is not null)
        {
            var key = $"{resolved.FullName}|{assemblySimpleName}";
            if (!_explicitAllowedTypeKeys.Contains(key))
            {
                return null;
            }
        }

        return resolved;
    }

    private static bool IsAllowedAssemblyName(string assemblySimpleName)
    {
        foreach (var blockedPrefix in DisallowedAssemblyPrefixes)
        {
            if (assemblySimpleName.StartsWith(blockedPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        if (string.Equals(assemblySimpleName, "API", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var prefix in AllowedAssemblyPrefixes)
        {
            if (assemblySimpleName.StartsWith(prefix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return assemblySimpleName.EndsWith(".Tests", StringComparison.Ordinal);
    }

    private static bool IsEligibleEventClrType([NotNullWhen(true)] Type? candidate)
    {
        if (candidate is null || !candidate.IsClass || candidate.IsAbstract || candidate.ContainsGenericParameters)
        {
            return false;
        }

        if (
            typeof(Exception).IsAssignableFrom(candidate)
            || typeof(Delegate).IsAssignableFrom(candidate)
            || typeof(Stream).IsAssignableFrom(candidate)
        )
        {
            return false;
        }

        return typeof(IDomainEvent).IsAssignableFrom(candidate)
            || typeof(IIntegrationEvent).IsAssignableFrom(candidate);
    }
}
