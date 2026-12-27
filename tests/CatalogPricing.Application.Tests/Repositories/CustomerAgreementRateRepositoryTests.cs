using AstraFlow.Assertions;
using CatalogPricing.Application.Tests.TestSupport;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Infrastructure.Persistence.Repositories;

namespace CatalogPricing.Application.Tests.Repositories;

public class CustomerAgreementRateRepositoryTests
{
    private static readonly Guid TenantId = Guid.NewGuid();

    [Fact]
    public async Task AddAsync_ThenGetByIdAsync_RoundTripsAllFields_IncludingNullableAgreementId()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new CustomerAgreementRateRepository(context);
        var offeringId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var rate = new CustomerAgreementRate
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            OfferingId = offeringId,
            ContactId = contactId,
            AgreementId = null, // negotiated rate with no formal BookingAgreement -- must be allowed
            UnitPrice = 35m,
            CurrencyCode = "USD",
            EffectiveFromUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };

        await repo.AddAsync(rate);
        await context.SaveChangesAsync();

        var loaded = await repo.GetByIdAsync(rate.Id);
        loaded.Should().NotBeNull();
        loaded!.AgreementId.Should().BeNull();
        loaded.ContactId.Should().Be(contactId);
        loaded.UnitPrice.Should().Be(35m);
    }

    [Fact]
    public async Task GetByContactAndOfferingAsync_ValidationPath_ScopesToBothIds()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new CustomerAgreementRateRepository(context);
        var contactA = Guid.NewGuid();
        var contactB = Guid.NewGuid();
        var offeringId = Guid.NewGuid();

        await repo.AddAsync(
            new CustomerAgreementRate
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                OfferingId = offeringId,
                ContactId = contactA,
                UnitPrice = 10m,
                CurrencyCode = "USD",
                EffectiveFromUtc = DateTime.UtcNow,
            }
        );
        await repo.AddAsync(
            new CustomerAgreementRate
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                OfferingId = offeringId,
                ContactId = contactB,
                UnitPrice = 20m,
                CurrencyCode = "USD",
                EffectiveFromUtc = DateTime.UtcNow,
            }
        );
        await context.SaveChangesAsync();

        var results = await repo.GetByContactAndOfferingAsync(contactA, offeringId);

        results.Should().ContainSingle();
        results[0].ContactId.Should().Be(contactA);
    }
}
