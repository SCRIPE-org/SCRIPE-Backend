using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Application.Tests.Persistence;

public sealed class VenueAuditRedactionMetadataTests
{
    [Fact]
    public void Guest_access_credentials_and_operator_reason_are_redacted_from_audit_payloads()
    {
        AssertRedacted(nameof(GuestReservationAccess.TokenHash));
        AssertRedacted(nameof(GuestReservationAccess.RevokedReason));
        AssertRedacted<BookingIdempotencyRecord>(nameof(BookingIdempotencyRecord.Key));
        AssertRedacted<BookingIdempotencyRecord>(nameof(BookingIdempotencyRecord.ValueJson));
        AssertRedacted<BookingIdempotencyRecord>(nameof(BookingIdempotencyRecord.ErrorMessage));
    }

    private static void AssertRedacted(string propertyName)
    {
        var property = typeof(GuestReservationAccess).GetProperty(propertyName);
        Assert.NotNull(property);
        Assert.True(
            property!.IsDefined(typeof(AuditRedactedAttribute), true),
            $"GuestReservationAccess.{propertyName}"
        );
    }

    private static void AssertRedacted<T>(string propertyName)
    {
        var property = typeof(T).GetProperty(propertyName);
        Assert.NotNull(property);
        Assert.True(
            property!.IsDefined(typeof(AuditRedactedAttribute), true),
            $"{typeof(T).Name}.{propertyName}"
        );
    }
}
