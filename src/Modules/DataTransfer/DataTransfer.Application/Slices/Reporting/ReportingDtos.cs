using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Core.Application.Documents;

namespace DataTransfer.Application.DTOs;

/// <summary>
/// Summary projection of a registered report provider returned by <c>GET /api/v1/reports/catalog</c>.
/// </summary>
public sealed record ReportCatalogItemDto(
    string ReportKey,
    string OwningModule,
    string TitleEn,
    string TitleAr,
    string DescriptionEn,
    string DescriptionAr,
    DocumentArtifactClass ArtifactClass,
    IReadOnlyList<DocumentFormat> SupportedFormats,
    DocumentOrientation DefaultOrientation,
    int? EstimatedMaxSyncRows,
    bool IsFeatureEnabled,
    bool CanGenerate
);

/// <summary>
/// Request payload for <c>POST /api/v1/reports/generate</c>.
/// Supports both canonical <c>FromUtc</c>/<c>ToUtc</c> and frontend alias <c>DateFrom</c>/<c>DateTo</c> fields,
/// plus scalar JSON values inside <c>Filters</c> (string, number, boolean).
/// </summary>
public sealed record GenerateReportRequestDto(
    string ReportKey,
    DocumentFormat Format = DocumentFormat.Pdf,
    string Locale = "en",
    string? TimeZoneId = null,
    DateTime? FromUtc = null,
    DateTime? ToUtc = null,
    string? Search = null,
    [property: JsonConverter(typeof(FlexibleStringDictionaryJsonConverter))]
        IReadOnlyDictionary<string, string>? Filters = null,
    DocumentOrientation? Orientation = null,
    bool PreferTenantBranding = true,
    bool RunInBackground = false,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    string? FilenamePrefix = null
);

/// <summary>
/// Converts JSON objects whose property values may be strings, numbers, or booleans into a string dictionary.
/// </summary>
internal sealed class FlexibleStringDictionaryJsonConverter
    : JsonConverter<IReadOnlyDictionary<string, string>?>
{
    public override IReadOnlyDictionary<string, string>? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        if (reader.TokenType == JsonTokenType.Null)
            return null;

        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException("Expected JSON object for report filters.");

        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
                return dict;

            if (reader.TokenType != JsonTokenType.PropertyName)
                throw new JsonException("Expected property name in report filters.");

            var key = reader.GetString();
            if (!reader.Read())
                throw new JsonException("Unexpected end of JSON while reading filter value.");

            string? value = reader.TokenType switch
            {
                JsonTokenType.Null => null,
                JsonTokenType.String => reader.GetString(),
                JsonTokenType.True => "true",
                JsonTokenType.False => "false",
                JsonTokenType.Number => reader.TryGetInt64(out var l)
                    ? l.ToString(CultureInfo.InvariantCulture)
                    : reader.GetDouble().ToString(CultureInfo.InvariantCulture),
                _ => throw new JsonException(
                    $"Unsupported JSON token '{reader.TokenType}' for filter '{key}'."
                ),
            };

            if (!string.IsNullOrWhiteSpace(key) && value is not null)
                dict[key] = value;
        }

        throw new JsonException("Unterminated JSON object for report filters.");
    }

    public override void Write(
        Utf8JsonWriter writer,
        IReadOnlyDictionary<string, string>? value,
        JsonSerializerOptions options
    )
    {
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStartObject();
        foreach (var (k, v) in value)
        {
            writer.WriteString(k, v);
        }
        writer.WriteEndObject();
    }
}

/// <summary>
/// Outcome returned from <see cref="Abstractions.IReportOrchestrator.GenerateReportAsync"/>:
/// contains either an inline <see cref="GeneratedDocumentFile"/> (200 OK) or a queued <see cref="DataTransferJobDto"/> (202 Accepted).
/// </summary>
public sealed record GenerateReportResultDto(
    bool ExecutedSynchronously,
    GeneratedDocumentFile? File = null,
    DataTransferJobDto? QueuedJob = null
);
