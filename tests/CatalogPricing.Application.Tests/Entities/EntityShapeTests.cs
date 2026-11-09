using AwesomeAssertions;
using CatalogPricing.Domain.Entities;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CatalogPricing.Application.Tests.Entities;

/// <summary>
/// Verifies every one of the 12 CatalogPricing entities follows the mandatory shape (Architecture
/// Map §15 <c>BE-002/003</c>): <c>AuditableEntity&lt;Guid&gt;</c> + <c>ITenantAwareEntity</c>, and
/// that each entity's declared default status/enum values match what the entity's own doc comments
/// promise (e.g. a brand-new <see cref="Offering"/> starts <see cref="OfferingStatus.Draft"/>, never
/// silently <see cref="OfferingStatus.Published"/>).
/// </summary>
public class EntityShapeTests
{
    public static IEnumerable<object[]> AllEntityTypes =>
        new[]
        {
            typeof(CatalogItem),
            typeof(Offering),
            typeof(ResourceRentalOffering),
            typeof(PriceBook),
            typeof(PriceBookVersion),
            typeof(PriceEntry),
            typeof(PricingRule),
            typeof(CustomerAgreementRate),
            typeof(DiscountRule),
            typeof(TaxCategory),
            typeof(PriceQuote),
            typeof(PriceQuoteLine),
        }.Select(t => new object[] { t });

    [Theory]
    [MemberData(nameof(AllEntityTypes))]
    public void Entity_InheritsAuditableEntityOfGuid(Type entityType)
    {
        entityType
            .BaseType.Should()
            .Be(
                typeof(AuditableEntity<Guid>),
                $"{entityType.Name} must derive directly from AuditableEntity<Guid> per BE-002/003"
            );
    }

    [Theory]
    [MemberData(nameof(AllEntityTypes))]
    public void Entity_ImplementsITenantAwareEntity(Type entityType)
    {
        typeof(ITenantAwareEntity)
            .IsAssignableFrom(entityType)
            .Should()
            .BeTrue(
                $"{entityType.Name} must implement ITenantAwareEntity so BaseDbContext.ApplyTenantFilters scopes it (CO-01)"
            );
    }

    [Theory]
    [MemberData(nameof(AllEntityTypes))]
    public void Entity_HasNullableGuidTenantIdProperty(Type entityType)
    {
        var property = entityType.GetProperty("TenantId");
        property.Should().NotBeNull();
        property!.PropertyType.Should().Be(typeof(Guid?));
    }

    [Fact]
    public void CatalogItem_DefaultsToDraftStatus()
    {
        new CatalogItem().Status.Should().Be(CatalogItemStatus.Draft);
    }

    [Fact]
    public void Offering_DefaultsToDraftStatus_NeverPublished()
    {
        new Offering().Status.Should().Be(OfferingStatus.Draft);
    }

    [Fact]
    public void PriceBook_DefaultsToActiveStatus()
    {
        new PriceBook().Status.Should().Be(PriceBookStatus.Active);
    }

    [Fact]
    public void PriceBookVersion_DefaultsToDraftStatus_NeverPublished()
    {
        // Architecture Map §4.3: PriceBookVersion is "immutable once published". A freshly
        // constructed version must never default to Published.
        new PriceBookVersion()
            .Status.Should()
            .Be(PriceBookVersionStatus.Draft);
    }

    [Fact]
    public void PricingRule_DefaultsToFixedPriceAndExclusiveStacking()
    {
        var rule = new PricingRule();
        rule.CalculationType.Should().Be(CalculationType.FixedPrice);
        rule.StackingPolicy.Should().Be(StackingPolicy.Exclusive);
    }

    [Fact]
    public void DiscountRule_DefaultsToPercentageOffAndExclusiveStacking()
    {
        var rule = new DiscountRule();
        rule.CalculationType.Should().Be(DiscountCalculationType.PercentageOff);
        rule.StackingPolicy.Should().Be(StackingPolicy.Exclusive);
    }

    [Fact]
    public void TaxCategory_DefaultsToActiveStatus()
    {
        new TaxCategory().Status.Should().Be(TaxCategoryStatus.Active);
    }

    [Fact]
    public void PriceQuote_DefaultsToActiveStatus_NeverConverted()
    {
        // A quote must never be born already Converted — D-22: "a quote does not itself reserve...
        // is not a guarantee of entitlement capacity".
        new PriceQuote()
            .Status.Should()
            .Be(PriceQuoteStatus.Active);
    }

    [Fact]
    public void PriceQuote_DefaultsToQuantityOne()
    {
        new PriceQuote().Quantity.Should().Be(1);
    }

    [Fact]
    public void Reservation_And_CatalogPricing_ReferenceIds_AreBareGuids_NoNavigationProperties()
    {
        // AGENTS.md §6.1: no cross-module EF navigation/FK. Assert the cross-module reference
        // properties on the two entities that carry one are plain Guid/Guid? — never a navigation
        // property to a type outside this module's own Entities namespace.
        typeof(CustomerAgreementRate)
            .GetProperty("PartyId")!
            .PropertyType.Should()
            .Be(typeof(Guid));
        typeof(CustomerAgreementRate)
            .GetProperty("AgreementId")!
            .PropertyType.Should()
            .Be(typeof(Guid?));
        typeof(ResourceRentalOffering)
            .GetProperty("ResourceId")!
            .PropertyType.Should()
            .Be(typeof(Guid));
        typeof(PriceQuote).GetProperty("PartyId")!.PropertyType.Should().Be(typeof(Guid));
    }
}
