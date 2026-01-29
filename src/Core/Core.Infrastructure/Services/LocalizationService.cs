using System.Globalization;
using Core.Application.Abstractions;
using Microsoft.Extensions.Localization;

namespace Core.Infrastructure.Services;

/// <summary>
/// Localization service implementation using resource files.
/// </summary>
public sealed class LocalizationService : ILocalizationService
{
    private readonly IStringLocalizer _localizer;
    private static readonly string[] _supportedCultures = ["en", "ar"];

    public LocalizationService(IStringLocalizerFactory factory)
    {
        _localizer = factory.Create("SharedResource", "Core.Infrastructure");
    }

    public string GetString(string key)
    {
        var result = _localizer[key];
        return result.ResourceNotFound ? key : result.Value;
    }

    public string GetString(string key, params object[] args)
    {
        var result = _localizer[key, args];
        return result.ResourceNotFound ? string.Format(key, args) : result.Value;
    }

    public string CurrentCulture => CultureInfo.CurrentCulture.TwoLetterISOLanguageName;

    public IReadOnlyList<string> SupportedCultures => _supportedCultures;
}
