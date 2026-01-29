namespace Core.Application.Abstractions;

/// <summary>
/// Localization service abstraction.
/// </summary>
public interface ILocalizationService
{
    /// <summary>
    /// Get a localized string by key.
    /// </summary>
    /// <param name="key">Resource key.</param>
    /// <returns>Localized string.</returns>
    string GetString(string key);

    /// <summary>
    /// Get a localized string with format arguments.
    /// </summary>
    /// <param name="key">Resource key.</param>
    /// <param name="args">Format arguments.</param>
    /// <returns>Localized string.</returns>
    string GetString(string key, params object[] args);

    /// <summary>
    /// Get the current culture name.
    /// </summary>
    string CurrentCulture { get; }

    /// <summary>
    /// Get all supported cultures.
    /// </summary>
    IReadOnlyList<string> SupportedCultures { get; }
}
