using System.Text.Json;
using Core.Application.Common;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Application.Services;

/// <summary>
/// Shared <see cref="BookingIdempotencyRecord"/> &lt;-&gt; <see cref="Result{TValue}"/> mapping,
/// used both by <c>PersistentBookingIdempotencyStore</c> (the general-purpose D-09
/// <c>IIdempotencyStore</c>) and by <c>CreateHoldCommandHandler</c>'s own direct repository use
/// (see that handler for why it does not go through the generic store). Kept in Application so
/// Infrastructure can depend on it without inverting the dependency direction.
/// </summary>
public static class BookingIdempotencyRecordMapper
{
    public static Result<TResult> Deserialize<TResult>(BookingIdempotencyRecord record)
    {
        if (record.ValueTypeName is not null && record.ValueTypeName != typeof(TResult).FullName)
        {
            throw new InvalidOperationException(
                $"Idempotency key '{record.OperationName}:{record.Key}' was already used with a " +
                $"different result type ({record.ValueTypeName} vs {typeof(TResult).FullName}). " +
                "An idempotency key must be unique per operation shape.");
        }

        if (record.IsSuccess)
        {
            var value = record.ValueJson is null
                ? default!
                : JsonSerializer.Deserialize<TResult>(record.ValueJson)!;
            return Result.Success(value);
        }

        var error = new Error(
            record.ErrorCode ?? string.Empty,
            record.ErrorMessage ?? string.Empty,
            record.ErrorType is not null ? Enum.Parse<ErrorType>(record.ErrorType) : ErrorType.Failure);
        return Result.Failure<TResult>(error);
    }

    public static BookingIdempotencyRecord ToRecord<TResult>(
        Guid tenantId, string operationName, string key, Result<TResult> result)
    {
        var record = new BookingIdempotencyRecord
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OperationName = operationName,
            Key = key,
            IsSuccess = result.IsSuccess,
        };

        if (result.IsSuccess)
        {
            record.ValueJson = JsonSerializer.Serialize(result.Value);
            record.ValueTypeName = typeof(TResult).FullName;
        }
        else
        {
            record.ErrorCode = result.Error.Code;
            record.ErrorMessage = result.Error.Message;
            record.ErrorType = result.Error.Type.ToString();
        }

        return record;
    }
}
