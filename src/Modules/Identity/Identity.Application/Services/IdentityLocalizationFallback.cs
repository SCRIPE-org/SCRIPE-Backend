using Core.Application.Localization;

namespace Identity.Application.Services;

/// <summary>
/// Resolves localized messages from <see cref="ILocalizer"/> while providing deterministic fallbacks
/// when localizer instances or keys are omitted in isolated unit tests.
/// </summary>
public static class IdentityLocalizationFallback
{
    /// <summary>
    /// Gets the localized string for <paramref name="key"/> or returns <paramref name="fallback"/> if unresolved.
    /// </summary>
    public static string Get(ILocalizer? localizer, string key, string fallback)
    {
        if (localizer is null)
            return fallback;

        var value = localizer[key];
        return
            string.IsNullOrWhiteSpace(value) || string.Equals(value, key, StringComparison.Ordinal)
            ? fallback
            : value;
    }

    /// <summary>
    /// Gets the parameterized localized string for <paramref name="key"/> or returns <paramref name="fallback"/> if unresolved.
    /// </summary>
    public static string Get(ILocalizer? localizer, string key, object args, string fallback)
    {
        if (localizer is null)
            return fallback;

        var value = localizer[key, args];
        return
            string.IsNullOrWhiteSpace(value) || string.Equals(value, key, StringComparison.Ordinal)
            ? fallback
            : value;
    }

    /// <summary>
    /// Gets the localized entity not-found message or returns <paramref name="fallback"/> if unresolved.
    /// </summary>
    public static string NotFound(ILocalizer? localizer, string entityName, string fallback)
    {
        if (localizer is null)
            return fallback;

        var value = localizer.NotFound(entityName);
        return
            string.IsNullOrWhiteSpace(value)
            || string.Equals(value, "entity.notFound", StringComparison.Ordinal)
            || string.Equals(value, "notFound", StringComparison.Ordinal)
            ? fallback
            : value;
    }
}
