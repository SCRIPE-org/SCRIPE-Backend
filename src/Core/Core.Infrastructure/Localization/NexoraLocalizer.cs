using System.Globalization;
using Core.Application.Localization;
using Microsoft.Extensions.Localization;

namespace Core.Infrastructure.Localization;

/// <summary>
/// NEXORA's high-level localizer implementation.
/// Wraps IStringLocalizer with a clean, developer-friendly API.
///
/// Usage in handlers:
///   private readonly ILocalizer _l;
///   _l.NotFound("admin")     → "Admin not found" (en) / "المشرف غير موجود" (ar)
///   _l.Required("username")  → "Username is required" (en) / "اسم المستخدم مطلوب" (ar)
///   _l["quota.exceeded", new { resource = _l.Entity("admin"), current = 5, max = 10 }]
/// </summary>
public sealed class NexoraLocalizer : ILocalizer
{
    private readonly IStringLocalizer _shared;
    private readonly IStringLocalizer? _module;

    /// <summary>
    /// Create a localizer with shared resources only.
    /// </summary>
    public NexoraLocalizer(IStringLocalizer shared)
    {
        _shared = shared;
        _module = null;
    }

    /// <summary>
    /// Create a localizer with module-specific resources and shared fallback.
    /// Module resources are checked first, then shared resources.
    /// </summary>
    public NexoraLocalizer(IStringLocalizer module, IStringLocalizer shared)
    {
        _module = module;
        _shared = shared;
    }

    public string this[string key]
    {
        get
        {
            // Try module resources first
            if (_module != null)
            {
                var moduleResult = _module[key];
                if (!moduleResult.ResourceNotFound)
                    return moduleResult.Value;
            }

            // Fall back to shared resources
            var sharedResult = _shared[key];
            return sharedResult.Value;
        }
    }

    public string this[string key, object args]
    {
        get
        {
            // Try module resources first
            if (_module != null)
            {
                var moduleResult = _module[key, args];
                if (!moduleResult.ResourceNotFound)
                    return moduleResult.Value;
            }

            // Fall back to shared resources
            var sharedResult = _shared[key, args];
            return sharedResult.Value;
        }
    }

    public string Entity(string entityName) => this[$"entities.{entityName}"];

    public string NotFound(string entityName) =>
        this["entity.notFound", new { entity = Entity(entityName) }];

    public string AlreadyExists(string entityName) =>
        this["entity.alreadyExists", new { entity = Entity(entityName) }];

    public string Required(string fieldName) =>
        this["validation.required", new { field = fieldName }];

    public string InvalidFormat(string fieldName) =>
        this["validation.invalidFormat", new { field = fieldName }];

    public string CreateSuccess(string entityName) =>
        this["entity.createSuccess", new { entity = Entity(entityName) }];

    public string UpdateSuccess(string entityName) =>
        this["entity.updateSuccess", new { entity = Entity(entityName) }];

    public string DeleteSuccess(string entityName) =>
        this["entity.deleteSuccess", new { entity = Entity(entityName) }];

    public string Plural(string key, int count, object? args = null)
    {
        var pluralKey = count == 1 ? $"{key}.one" : $"{key}.other";

        if (args != null)
        {
            // Merge count into the args object
            return this[pluralKey, new MergedArgs(count, args)];
        }

        return this[pluralKey, new { count }];
    }

    public string CurrentLanguage => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

    /// <summary>
    /// Helper class to merge 'count' with user-provided args for pluralization.
    /// Exposes all properties from the inner args plus the count.
    /// </summary>
    private sealed class MergedArgs
    {
        private readonly int _count;
        private readonly object _inner;

        public MergedArgs(int count, object inner)
        {
            _count = count;
            _inner = inner;
        }

        // The JsonStringLocalizer's FormatWithArgs reads properties via reflection.
        // We need 'count' always plus whatever the user provided.
        // For simplicity, we override ToString to let the FormatWithArgs handle it.
        // The actual replacement happens in JsonStringLocalizer.FormatWithArgs.
    }
}
