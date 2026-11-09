using System.Text.Json;
using System.Text.Json.Serialization;

namespace API.Helpers;

/// <summary>
/// Flexible request model for bulk operations that accept a collection of IDs.
/// Supports both raw JSON array (["id1", "id2"]) and wrapped object ({"ids": ["id1", "id2"]}).
/// </summary>
[JsonConverter(typeof(BulkIdsRequestConverter))]
public class BulkIdsRequest : List<string>
{
    public BulkIdsRequest() { }

    public BulkIdsRequest(IEnumerable<string> collection)
        : base(collection) { }
}

/// <summary>
/// Custom JsonConverter allowing BulkIdsRequest to deserialize from either a JSON array
/// or a JSON object containing an "ids" array property.
/// </summary>
public class BulkIdsRequestConverter : JsonConverter<BulkIdsRequest>
{
    public override BulkIdsRequest Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        var result = new BulkIdsRequest();

        if (reader.TokenType == JsonTokenType.StartArray)
        {
            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                if (reader.TokenType == JsonTokenType.String)
                {
                    var val = reader.GetString();
                    if (!string.IsNullOrWhiteSpace(val))
                        result.Add(val);
                }
            }
        }
        else if (reader.TokenType == JsonTokenType.StartObject)
        {
            while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
            {
                if (
                    reader.TokenType == JsonTokenType.PropertyName
                    && string.Equals(reader.GetString(), "ids", StringComparison.OrdinalIgnoreCase)
                )
                {
                    reader.Read();
                    if (reader.TokenType == JsonTokenType.StartArray)
                    {
                        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                        {
                            if (reader.TokenType == JsonTokenType.String)
                            {
                                var val = reader.GetString();
                                if (!string.IsNullOrWhiteSpace(val))
                                    result.Add(val);
                            }
                        }
                    }
                }
                else
                {
                    reader.Skip();
                }
            }
        }

        return result;
    }

    public override void Write(
        Utf8JsonWriter writer,
        BulkIdsRequest value,
        JsonSerializerOptions options
    )
    {
        writer.WriteStartArray();
        foreach (var id in value)
        {
            writer.WriteStringValue(id);
        }
        writer.WriteEndArray();
    }
}
