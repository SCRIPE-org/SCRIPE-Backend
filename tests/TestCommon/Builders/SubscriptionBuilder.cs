using Core.Domain.Enums;
using Entitlements.Domain.Entities;

namespace TestCommon.Builders;

/// <summary>
/// Fluent builder for creating TenantSubscription test entities.
/// Usage: new SubscriptionBuilder().Active().WithEdition(edId).Build()
/// </summary>
public class SubscriptionBuilder
{
    private Guid _id = Guid.NewGuid();
    private Guid _tenantId = Guid.NewGuid();
    private Guid _editionId = Guid.NewGuid();
    private SubscriptionType _type = SubscriptionType.Monthly;
    private SubscriptionStatus _status = SubscriptionStatus.Active;
    private DateTime _startDate = DateTime.UtcNow;
    private DateTime? _endDate;
    private DateTime? _trialEndsAt;
    private DateTime? _gracePeriodEndsAt;
    private Currency _currency = Currency.USD;
    private decimal _baseAmount = 29.99m;
    private decimal _adjustmentAmount;
    private decimal _totalAmount = 29.99m;
    private decimal _totalAmountUsd = 29.99m;
    private decimal _exchangeRateToUsd = 1.0m;
    private decimal _promotionDiscount;
    private string? _gatewayCustomerId;
    private string? _gatewaySubscriptionId;
    private Edition? _edition;
    private bool _isActive = true;

    public SubscriptionBuilder WithId(Guid id)
    {
        _id = id;
        return this;
    }

    public SubscriptionBuilder WithTenant(Guid tenantId)
    {
        _tenantId = tenantId;
        return this;
    }

    public SubscriptionBuilder WithEdition(Guid editionId)
    {
        _editionId = editionId;
        return this;
    }

    public SubscriptionBuilder WithEditionNav(Edition edition)
    {
        _edition = edition;
        _editionId = edition.Id;
        return this;
    }

    public SubscriptionBuilder WithType(SubscriptionType type)
    {
        _type = type;
        return this;
    }

    public SubscriptionBuilder WithStatus(SubscriptionStatus status)
    {
        _status = status;
        return this;
    }

    public SubscriptionBuilder Active()
    {
        _status = SubscriptionStatus.Active;
        _isActive = true;
        return this;
    }

    public SubscriptionBuilder PendingPayment()
    {
        _status = SubscriptionStatus.PendingPayment;
        _isActive = false;
        return this;
    }

    public SubscriptionBuilder Trialing()
    {
        _status = SubscriptionStatus.Trialing;
        _type = SubscriptionType.Trial;
        _trialEndsAt = DateTime.UtcNow.AddDays(14);
        return this;
    }

    public SubscriptionBuilder PastDue()
    {
        _status = SubscriptionStatus.PastDue;
        _gracePeriodEndsAt = DateTime.UtcNow.AddDays(7);
        return this;
    }

    public SubscriptionBuilder Suspended()
    {
        _status = SubscriptionStatus.Suspended;
        _isActive = false;
        return this;
    }

    public SubscriptionBuilder Canceled()
    {
        _status = SubscriptionStatus.Canceled;
        _isActive = false;
        return this;
    }

    public SubscriptionBuilder WithCurrency(Currency currency)
    {
        _currency = currency;
        return this;
    }

    public SubscriptionBuilder WithAmount(decimal amount)
    {
        _baseAmount = amount;
        _totalAmount = amount;
        _totalAmountUsd = amount;
        return this;
    }

    public SubscriptionBuilder WithPromoDiscount(decimal discount)
    {
        _promotionDiscount = discount;
        return this;
    }

    public SubscriptionBuilder WithAdjustmentAmount(decimal amount)
    {
        _adjustmentAmount = amount;
        return this;
    }

    public SubscriptionBuilder WithGatewayCustomerId(string id)
    {
        _gatewayCustomerId = id;
        return this;
    }

    public SubscriptionBuilder WithGatewaySubscriptionId(string id)
    {
        _gatewaySubscriptionId = id;
        return this;
    }

    public SubscriptionBuilder WithStartDate(DateTime date)
    {
        _startDate = date;
        return this;
    }

    public SubscriptionBuilder WithEndDate(DateTime date)
    {
        _endDate = date;
        return this;
    }

    public SubscriptionBuilder WithGracePeriodEndsAt(DateTime date)
    {
        _gracePeriodEndsAt = date;
        return this;
    }

    public TenantSubscription Build()
    {
        return new TenantSubscription
        {
            Id = _id,
            TenantId = _tenantId,
            EditionId = _editionId,
            Type = _type,
            Status = _status,
            StartDate = _startDate,
            EndDate = _endDate,
            TrialEndsAt = _trialEndsAt,
            GracePeriodEndsAt = _gracePeriodEndsAt,
            Currency = _currency,
            BaseAmount = _baseAmount,
            AdjustmentAmount = _adjustmentAmount,
            TotalAmount = _totalAmount,
            TotalAmountUsd = _totalAmountUsd,
            ExchangeRateToUsd = _exchangeRateToUsd,
            PromotionDiscount = _promotionDiscount,
            GatewayCustomerId = _gatewayCustomerId,
            GatewaySubscriptionId = _gatewaySubscriptionId,
            Edition = _edition!,
            IsActive = _isActive,
            CreatedAt = DateTime.UtcNow,
        };
    }
}
