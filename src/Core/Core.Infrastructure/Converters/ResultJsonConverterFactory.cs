using System.Text.Json;
using System.Text.Json.Serialization;
using Core.Application.Common;

namespace Core.Infrastructure.Converters;

/// <summary>
/// JsonConverterFactory that handles Result and Result{T} serialization/deserialization.
/// Required because Result types use protected constructors that System.Text.Json cannot invoke.
/// Registered in RedisCacheService's JsonSerializerOptions.
/// </summary>
public sealed class ResultJsonConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert)
    {
        if (typeToConvert == typeof(Result))
            return true;

        if (
            typeToConvert.IsGenericType
            && typeToConvert.GetGenericTypeDefinition() == typeof(Result<>)
        )
            return true;

        return false;
    }

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        if (typeToConvert == typeof(Result))
            return new ResultConverter();

        var valueType = typeToConvert.GetGenericArguments()[0];
        var converterType = typeof(ResultOfTConverter<>).MakeGenericType(valueType);
        return (JsonConverter)Activator.CreateInstance(converterType)!;
    }
}

/// <summary>
/// Handles non-generic Result serialization/deserialization.
/// </summary>
internal sealed class ResultConverter : JsonConverter<Result>
{
    public override Result Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        using var doc = JsonDocument.ParseValue(ref reader);
        var root = doc.RootElement;

        var isSuccess = root.GetProperty("IsSuccess").GetBoolean();

        if (isSuccess)
            return Result.Success();

        var error = DeserializeError(root, options);
        return Result.Failure(error);
    }

    public override void Write(Utf8JsonWriter writer, Result value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteBoolean("IsSuccess", value.IsSuccess);
        writer.WritePropertyName("Error");
        JsonSerializer.Serialize(writer, value.Error, options);
        writer.WriteEndObject();
    }

    internal static Error DeserializeError(JsonElement root, JsonSerializerOptions options)
    {
        if (
            !root.TryGetProperty("Error", out var errorElement)
            || errorElement.ValueKind == JsonValueKind.Null
        )
            return Error.None;

        var code = errorElement.TryGetProperty("Code", out var c) ? c.GetString() ?? "" : "";
        var message = errorElement.TryGetProperty("Message", out var m) ? m.GetString() ?? "" : "";
        var type = errorElement.TryGetProperty("Type", out var t)
            ? (ErrorType)t.GetInt32()
            : ErrorType.Failure;

        return new Error(code, message, type);
    }
}

/// <summary>
/// Handles generic Result{T} serialization/deserialization.
/// Serializes: { IsSuccess, Error, Value }
/// Deserializes: Reconstructs via Result.Success{T}() or Result.Failure{T}() factory methods.
/// </summary>
internal sealed class ResultOfTConverter<T> : JsonConverter<Result<T>>
{
    public override Result<T> Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        using var doc = JsonDocument.ParseValue(ref reader);
        var root = doc.RootElement;

        var isSuccess = root.GetProperty("IsSuccess").GetBoolean();

        if (isSuccess)
        {
            if (
                root.TryGetProperty("Value", out var valueElement)
                && valueElement.ValueKind != JsonValueKind.Null
            )
            {
                var value = JsonSerializer.Deserialize<T>(valueElement.GetRawText(), options);
                return Result.Success(value!);
            }

            return Result.Success(default(T)!);
        }

        var error = ResultConverter.DeserializeError(root, options);
        return Result.Failure<T>(error);
    }

    public override void Write(
        Utf8JsonWriter writer,
        Result<T> value,
        JsonSerializerOptions options
    )
    {
        writer.WriteStartObject();
        writer.WriteBoolean("IsSuccess", value.IsSuccess);

        writer.WritePropertyName("Error");
        JsonSerializer.Serialize(writer, value.Error, options);

        writer.WritePropertyName("Value");
        if (value.IsSuccess)
        {
            JsonSerializer.Serialize(writer, value.Value, options);
        }
        else
        {
            writer.WriteNullValue();
        }

        writer.WriteEndObject();
    }
}
