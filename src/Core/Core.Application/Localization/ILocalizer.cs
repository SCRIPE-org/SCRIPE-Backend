namespace Core.Application.Localization;

/// <summary>
/// SCRIPE's high-level localization interface.
/// Provides a clean, developer-friendly API on top of ASP.NET Core's IStringLocalizer.
///
/// Usage in handlers:
///   _l["validation.required", new { field = _l.Entity("username") }]
///   _l.NotFound("admin")     → "Admin not found" (en) / "المشرف غير موجود" (ar)
///   _l.AlreadyExists("role") → "Role already exists" (en) / "الدور موجود بالفعل" (ar)
/// </summary>
public interface ILocalizer
{
    /// <summary>
    /// Get a localized string by dot-notation key.
    /// Example: _l["validation.required"]
    /// </summary>
    string this[string key] { get; }

    /// <summary>
    /// Get a localized string with named parameters.
    /// Example: _l["validation.required", new { field = "Username" }]
    /// Named placeholders like {field}, {min}, {max} are replaced from the anonymous object.
    /// </summary>
    string this[string key, object args] { get; }

    /// <summary>
    /// Get a localized entity name.
    /// Looks up "entities.{entityName}" in the shared resource.
    /// Example: _l.Entity("admin") → "Admin" (en) / "المشرف" (ar)
    /// </summary>
    string Entity(string entityName);

    /// <summary>
    /// Get a localized "not found" message for an entity.
    /// Example: _l.NotFound("admin") → "Admin not found"
    /// </summary>
    string NotFound(string entityName);

    /// <summary>
    /// Get a localized "already exists" message for an entity.
    /// Example: _l.AlreadyExists("admin") → "Admin already exists"
    /// </summary>
    string AlreadyExists(string entityName);

    /// <summary>
    /// Get a localized "required" validation message for a field.
    /// Example: _l.Required("username") → "Username is required"
    /// </summary>
    string Required(string fieldName);

    /// <summary>
    /// Get a localized "invalid format" validation message for a field.
    /// Example: _l.InvalidFormat("email") → "Email format is invalid"
    /// </summary>
    string InvalidFormat(string fieldName);

    /// <summary>
    /// Get a localized "create success" message for an entity.
    /// Example: _l.CreateSuccess("admin") → "Admin created successfully"
    /// </summary>
    string CreateSuccess(string entityName);

    /// <summary>
    /// Get a localized "update success" message for an entity.
    /// Example: _l.UpdateSuccess("admin") → "Admin updated successfully"
    /// </summary>
    string UpdateSuccess(string entityName);

    /// <summary>
    /// Get a localized "delete success" message for an entity.
    /// Example: _l.DeleteSuccess("admin") → "Admin deleted successfully"
    /// </summary>
    string DeleteSuccess(string entityName);

    /// <summary>
    /// Get a pluralized string based on count.
    /// Looks up "{key}.one" or "{key}.other" and replaces {count}.
    /// Example: _l.Plural("plural.items", 1) → "1 item"
    ///          _l.Plural("plural.items", 5) → "5 items"
    /// </summary>
    string Plural(string key, int count, object? args = null);

    /// <summary>
    /// Get the current two-letter language code (e.g. "en", "ar").
    /// </summary>
    string CurrentLanguage { get; }
}
