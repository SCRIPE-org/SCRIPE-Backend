using CatalogPricing.Application.Abstractions;
using CatalogPricing.Application.Authorization;
using CatalogPricing.Application.Commands;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Application.Tests.Commands;

public sealed class OverridePriceQuoteCommandHandlerTests
{
    [Fact]
    public async Task Handle_PreservesCalculatedFactsAndWritesOneExplicitAuditableAdjustment()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var quoteId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var now = new DateTime(2026, 9, 18, 8, 0, 0, DateTimeKind.Utc);
        var quotes = Substitute.For<IPriceQuoteRepository>();
        var quoteLines = Substitute.For<IPriceQuoteLineRepository>();
        var overrides = Substitute.For<IPriceQuoteOverrideRepository>();
        var resources = Substitute.For<ISchedulableResourceReader>();
        var profiles = Substitute.For<IFacilityResourceProfileReader>();
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        var unitOfWork = Substitute.For<ICatalogPricingUnitOfWork>();
        var currentUser = Substitute.For<ICurrentUser>();
        var ids = Substitute.For<IIdEncryptionService>();
        var clock = Substitute.For<IDateTimeProvider>();
        var localizer = Substitute.For<ILocalizer>();
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(actorId);
        currentUser.HasPermission("catalog-pricing.override-price.manage").Returns(true);
        ids.TryDecrypt("quote").Returns(quoteId);
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => call.Arg<Guid>().ToString("N"));
        clock.UtcNow.Returns(now);
        localizer[Arg.Any<string>()].Returns("localized");
        var quote = new PriceQuote
        {
            Id = quoteId,
            TenantId = tenantId,
            QuoteNumber = "QTE-1",
            OfferingId = Guid.NewGuid(),
            SchedulableResourceId = resourceId,
            PartyId = Guid.NewGuid(),
            Quantity = 1,
            RequestedStartUtc = now.AddDays(1),
            RequestedEndUtc = now.AddDays(1).AddHours(1),
            CurrencyCode = "USD",
            GrandTotal = 100m,
            Status = PriceQuoteStatus.Active,
            ExpiresAtUtc = now.AddMinutes(30),
        };
        quotes.GetByIdAsync(quoteId, Arg.Any<CancellationToken>()).Returns(quote);
        overrides
            .GetByIdempotencyKeyAsync("override-key", Arg.Any<CancellationToken>())
            .Returns((PriceQuoteOverride?)null);
        overrides
            .GetByQuoteIdAsync(quoteId, Arg.Any<CancellationToken>())
            .Returns((PriceQuoteOverride?)null);
        quoteLines
            .GetByQuoteIdAsync(quoteId, Arg.Any<CancellationToken>())
            .Returns([
                new PriceQuoteLine
                {
                    Id = Guid.NewGuid(),
                    PriceQuoteId = quoteId,
                    SortOrder = 1,
                },
            ]);
        resources
            .GetByIdAsync(tenantId, resourceId, Arg.Any<CancellationToken>())
            .Returns(
                new SchedulableResourceSummary(resourceId, tenantId, profileId, IsPublished: true)
            );
        profiles
            .GetByIdAsync(tenantId, profileId, Arg.Any<CancellationToken>())
            .Returns(
                new FacilityResourceProfileSummary(
                    profileId,
                    tenantId,
                    "Court",
                    true,
                    true,
                    1,
                    Guid.NewGuid(),
                    Guid.NewGuid()
                )
            );
        scopeResolver
            .CanAccessAsync(
                tenantId,
                Arg.Any<OperationalScopeTarget>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        PriceQuoteOverride? capturedOverride = null;
        PriceQuoteLine? capturedLine = null;
        await overrides.AddAsync(
            Arg.Do<PriceQuoteOverride>(item => capturedOverride = item),
            Arg.Any<CancellationToken>()
        );
        await quoteLines.AddAsync(
            Arg.Do<PriceQuoteLine>(item => capturedLine = item),
            Arg.Any<CancellationToken>()
        );
        var handler = new OverridePriceQuoteCommandHandler(
            quotes,
            quoteLines,
            overrides,
            resources,
            new CatalogPricingOperationalScopeGuard(currentUser, profiles, scopeResolver),
            unitOfWork,
            currentUser,
            ids,
            clock,
            localizer,
            Substitute.For<ILogger<OverridePriceQuoteCommandHandler>>()
        );

        var result = await handler.Handle(
            new OverridePriceQuoteCommand(
                "quote",
                -15m,
                "Approved service recovery",
                "override-key"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        quote.GrandTotal.Should().Be(85m);
        capturedOverride.Should().NotBeNull();
        capturedOverride!.OriginalGrandTotal.Should().Be(100m);
        capturedOverride.OverriddenGrandTotal.Should().Be(85m);
        capturedOverride.ActorId.Should().Be(actorId);
        capturedLine.Should().NotBeNull();
        capturedLine!.LineType.Should().Be(PriceQuoteLineType.ManualAdjustment);
        capturedLine.Amount.Should().Be(-15m);
        capturedLine.SortOrder.Should().Be(2);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RejectsCallerWithoutDedicatedOverridePermission()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(Guid.NewGuid());
        currentUser.HasPermission("catalog-pricing.override-price.manage").Returns(false);
        var ids = Substitute.For<IIdEncryptionService>();
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns("localized");
        var handler = new OverridePriceQuoteCommandHandler(
            Substitute.For<IPriceQuoteRepository>(),
            Substitute.For<IPriceQuoteLineRepository>(),
            Substitute.For<IPriceQuoteOverrideRepository>(),
            Substitute.For<ISchedulableResourceReader>(),
            new CatalogPricingOperationalScopeGuard(
                currentUser,
                Substitute.For<IFacilityResourceProfileReader>(),
                Substitute.For<IOperationalScopeAccessResolver>()
            ),
            Substitute.For<ICatalogPricingUnitOfWork>(),
            currentUser,
            ids,
            Substitute.For<IDateTimeProvider>(),
            localizer,
            Substitute.For<ILogger<OverridePriceQuoteCommandHandler>>()
        );

        var result = await handler.Handle(
            new OverridePriceQuoteCommand("quote", 1m, "Reason", "key"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }
}
