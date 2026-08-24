using System.Text.Json;
using System.Text.Json.Serialization;

namespace CustomFields.Application.DTOs;

/// <summary>
/// Application/API scope for a custom-field definition. Persistence remains the existing
/// <c>TenantId</c>/<c>IsGloballyAvailable</c> pair; this enum is never stored.
/// </summary>
[JsonConverter(typeof(CustomFieldScopeJsonConverter))]
public enum CustomFieldScope
{
    Tenant = 1,
    PlatformOnly = 2,
    Global = 3,
}

/// <summary>
/// Stable application/API error codes for scope validation and authorization failures.
/// </summary>
public static class CustomFieldScopeErrorCodes
{
    public const string Required = "SCOPE_REQUIRED";
    public const string Conflict = "SCOPE_CONFLICT";
    public const string Forbidden = "SCOPE_FORBIDDEN";
    public const string Immutable = "SCOPE_IMMUTABLE";
}

/// <summary>
/// Trusted scope resolution. The persistence columns and response affordances are decided from
/// authenticated server context, never copied independently from payload data.
/// </summary>
public sealed record CustomFieldScopeDecision(
    CustomFieldScope Scope,
    Guid? TenantId,
    bool IsGloballyAvailable,
    bool CanManage,
    bool IsInherited);

/// <summary>
/// Converts between the API scope vocabulary and the existing persistence column pair.
/// </summary>
public static class CustomFieldScopeContract
{
    public static CustomFieldScope FromSource(Guid? tenantId, bool isGloballyAvailable) =>
        tenantId.HasValue
            ? CustomFieldScope.Tenant
            : isGloballyAvailable
                ? CustomFieldScope.Global
                : CustomFieldScope.PlatformOnly;

    public static bool IsGloballyAvailable(CustomFieldScope scope) =>
        scope == CustomFieldScope.Global;

    public static string ToWireToken(CustomFieldScope scope) => scope switch
    {
        CustomFieldScope.Tenant => "tenant",
        CustomFieldScope.PlatformOnly => "platform",
        CustomFieldScope.Global => "global",
        _ => throw new JsonException("Unsupported custom-field scope."),
    };
}

/// <summary>
/// Serializes the scope contract as the exact lowercase tenant/platform/global wire tokens.
/// </summary>
public sealed class CustomFieldScopeJsonConverter : JsonConverter<CustomFieldScope>
{
    public override CustomFieldScope Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException("Custom-field scope must be a lowercase string token.");
        }

        return reader.GetString() switch
        {
            "tenant" => CustomFieldScope.Tenant,
            "platform" => CustomFieldScope.PlatformOnly,
            "global" => CustomFieldScope.Global,
            _ => throw new JsonException("Custom-field scope must be tenant, platform, or global."),
        };
    }

    public override void Write(
        Utf8JsonWriter writer,
        CustomFieldScope value,
        JsonSerializerOptions options) =>
        writer.WriteStringValue(CustomFieldScopeContract.ToWireToken(value));
}
