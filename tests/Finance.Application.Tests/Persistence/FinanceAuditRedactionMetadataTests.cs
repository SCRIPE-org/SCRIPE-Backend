using Core.Domain.Abstractions;
using Finance.Domain.Entities;

namespace Finance.Application.Tests.Persistence;

public sealed class FinanceAuditRedactionMetadataTests
{
    [Fact]
    public void Receipt_idempotency_key_and_notes_are_redacted_from_audit_payloads()
    {
        AssertRedacted(nameof(PaymentReceipt.IdempotencyKey));
        AssertRedacted(nameof(PaymentReceipt.AcknowledgementNotes));
    }

    private static void AssertRedacted(string propertyName)
    {
        var property = typeof(PaymentReceipt).GetProperty(propertyName);
        Assert.NotNull(property);
        Assert.True(
            property!.IsDefined(typeof(AuditRedactedAttribute), true),
            $"PaymentReceipt.{propertyName}"
        );
    }
}
