namespace Finance.Application.DTOs;

public sealed record VenueMoneySummaryItem(
    string CurrencyCode,
    decimal CommercialValue,
    decimal Collected,
    decimal CollectedToday,
    decimal Outstanding,
    decimal Refunds,
    decimal NetCollected,
    int OpenReceivablesCount,
    int PaymentsCount,
    int UnallocatedPaymentsCount,
    decimal UnallocatedPaymentsAmount);

public sealed record VenueMoneySummaryResponse(
    IReadOnlyList<VenueMoneySummaryItem> Items,
    VenueMoneySummaryItem? Primary);

public sealed record VenueMoneyTrendBucket(
    string BucketLabel,
    DateTime TimestampUtc,
    decimal CommercialValue,
    decimal Collected,
    decimal Refunds,
    decimal NetCollected,
    string CurrencyCode);

public sealed record VenueMoneyTrendResponse(
    IReadOnlyList<VenueMoneyTrendBucket> Buckets);

public sealed record VenueMoneyResourcePerformance(
    string ResourceId,
    decimal CommercialValue,
    decimal Collected,
    decimal Outstanding,
    int InvoiceCount,
    int PaymentCount,
    string CurrencyCode);

public sealed record VenueMoneyResourcePerformanceResponse(
    IReadOnlyList<VenueMoneyResourcePerformance> Items);

public sealed record VenueMoneyTimeOfDayBucket(
    string TimeWindow,
    int StartHour,
    int EndHour,
    decimal CommercialValue,
    int BookingCount,
    string CurrencyCode);

public sealed record VenueMoneyTimeOfDayResponse(
    IReadOnlyList<VenueMoneyTimeOfDayBucket> Items);

public sealed record VenueMoneyPaymentMethodItem(
    string Method,
    decimal Amount,
    int Count,
    decimal Percentage,
    string CurrencyCode);

public sealed record VenueMoneyPaymentMethodsResponse(
    IReadOnlyList<VenueMoneyPaymentMethodItem> Items);
