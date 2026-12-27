using CatalogPricing.Application;
using CatalogPricing.Application.Abstractions;
using CatalogPricing.Application.Services;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Services;
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Application.Tests.Commands;

public sealed class PriceSnapshotCaptureServiceTests
{
    [Fact]
    public async Task CapturePending_NormalizesKeyAndConflictsWhenReplayIntentChanges()
    {
        var tenantId = Guid.NewGuid();
        var quoteId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var startUtc = DateTime.UtcNow.AddDays(1);
        var endUtc = startUtc.AddHours(1);
        var snapshots = Substitute.For<IPriceSnapshotRepository>();
        snapshots
            .GetByCaptureIdempotencyKeyAsync(tenantId, "capture-key", Arg.Any<CancellationToken>())
            .Returns(
                new PriceSnapshot
                {
                    TenantId = tenantId,
                    PriceQuoteId = quoteId,
                    ReservationId = reservationId,
                    ResourceId = resourceId,
                    PayerContactId = Guid.NewGuid(),
                    Quantity = 1,
                    RequestedStartUtc = startUtc,
                    RequestedEndUtc = endUtc,
                }
            );

        var service = new PriceSnapshotCaptureService(
            Substitute.For<IPriceQuoteRepository>(),
            Substitute.For<IPriceQuoteLineRepository>(),
            snapshots,
            Substitute.For<IPriceSnapshotLineRepository>(),
            Substitute.For<IResourceRentalOfferingRepository>(),
            Substitute.For<IOfferingRepository>(),
            Substitute.For<ICatalogPricingUnitOfWork>(),
            Substitute.For<ILocalizer>(),
            Substitute.For<ILogger<PriceSnapshotCaptureService>>()
        );

        var result = await service.CapturePendingAsync(
            new PriceSnapshotCaptureRequest(
                tenantId,
                quoteId,
                reservationId,
                resourceId,
                payerId,
                1,
                startUtc,
                endUtc,
                "  capture-key  ",
                null
            )
        );

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCodes.OperationConflict, result.Error.Code);
        await snapshots
            .Received(1)
            .GetByCaptureIdempotencyKeyAsync(tenantId, "capture-key", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MarkBound_AdvancesSnapshotAndQuoteTogetherOnlyAfterRsbConfirmation()
    {
        var tenantId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var quoteId = Guid.NewGuid();
        var snapshot = new PriceSnapshot
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PriceQuoteId = quoteId,
            ReservationId = reservationId,
            Status = PriceSnapshotStatus.PendingBinding,
        };
        var quote = new PriceQuote
        {
            Id = quoteId,
            TenantId = tenantId,
            QuoteNumber = "QTE-1",
            Status = PriceQuoteStatus.Active,
        };
        var snapshots = Substitute.For<IPriceSnapshotRepository>();
        var quotes = Substitute.For<IPriceQuoteRepository>();
        var unitOfWork = Substitute.For<ICatalogPricingUnitOfWork>();
        snapshots.GetByIdAsync(snapshot.Id, Arg.Any<CancellationToken>()).Returns(snapshot);
        quotes.GetByIdAsync(quoteId, Arg.Any<CancellationToken>()).Returns(quote);

        var service = new PriceSnapshotCaptureService(
            quotes,
            Substitute.For<IPriceQuoteLineRepository>(),
            snapshots,
            Substitute.For<IPriceSnapshotLineRepository>(),
            Substitute.For<IResourceRentalOfferingRepository>(),
            Substitute.For<IOfferingRepository>(),
            unitOfWork,
            Substitute.For<ILocalizer>(),
            Substitute.For<ILogger<PriceSnapshotCaptureService>>()
        );

        var result = await service.MarkBoundAsync(
            tenantId,
            snapshot.Id,
            reservationId,
            Guid.NewGuid(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        snapshot.Status.Should().Be(PriceSnapshotStatus.Bound);
        quote.Status.Should().Be(PriceQuoteStatus.Converted);
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetConfirmedDetail_MapsManualAdjustmentLineAndScopeProvenance()
    {
        var tenantId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();
        var sourceEntityId = Guid.NewGuid();
        var snapshot = new PriceSnapshot
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ReservationId = Guid.NewGuid(),
            ResourceId = Guid.Empty,
            PayerContactId = Guid.NewGuid(),
            CurrencyCode = "USD",
            SubtotalAmount = 100m,
            GrandTotal = 85m,
            Status = PriceSnapshotStatus.Bound,
            BranchId = branchId,
            SiteId = siteId,
            DepartmentId = departmentId,
            SourceEntityTypeKey = CatalogPricingEntityTypeCatalog.OfferingKey,
            SourceEntityId = sourceEntityId,
        };
        var snapshots = Substitute.For<IPriceSnapshotRepository>();
        var snapshotLines = Substitute.For<IPriceSnapshotLineRepository>();
        snapshots.GetByIdAsync(snapshot.Id, Arg.Any<CancellationToken>()).Returns(snapshot);
        snapshotLines
            .GetBySnapshotIdAsync(snapshot.Id, Arg.Any<CancellationToken>())
            .Returns([
                new PriceSnapshotLine
                {
                    Id = Guid.NewGuid(),
                    PriceSnapshotId = snapshot.Id,
                    Description = "Base charge",
                    LineType = PriceQuoteLineType.BaseCharge,
                    Amount = 100m,
                    SortOrder = 1,
                },
                new PriceSnapshotLine
                {
                    Id = Guid.NewGuid(),
                    PriceSnapshotId = snapshot.Id,
                    Description = "Manual override",
                    LineType = PriceQuoteLineType.ManualAdjustment,
                    Amount = -15m,
                    SortOrder = 2,
                },
            ]);

        var service = new PriceSnapshotCaptureService(
            Substitute.For<IPriceQuoteRepository>(),
            Substitute.For<IPriceQuoteLineRepository>(),
            snapshots,
            snapshotLines,
            Substitute.For<IResourceRentalOfferingRepository>(),
            Substitute.For<IOfferingRepository>(),
            Substitute.For<ICatalogPricingUnitOfWork>(),
            Substitute.For<ILocalizer>(),
            Substitute.For<ILogger<PriceSnapshotCaptureService>>()
        );

        var detail = await service.GetConfirmedDetailAsync(tenantId, snapshot.Id);

        detail.IsSuccess.Should().BeTrue();
        detail.Value.Summary.BranchId.Should().Be(branchId);
        detail.Value.Summary.SiteId.Should().Be(siteId);
        detail.Value.Summary.DepartmentId.Should().Be(departmentId);
        detail
            .Value.Summary.SourceEntityTypeKey.Should()
            .Be(CatalogPricingEntityTypeCatalog.OfferingKey);
        detail.Value.Summary.SourceEntityId.Should().Be(sourceEntityId);
        detail
            .Value.Lines.Should()
            .ContainSingle(l =>
                l.Kind == CommercialSnapshotLineKind.ManualAdjustment && l.Amount == -15m
            );
    }

    [Fact]
    public async Task CapturePending_FailsClosed_WhenSourceEntityTypeUnregisteredOrRegistryAbsent()
    {
        var startUtc = DateTime.UtcNow.AddDays(1);
        var request = new PriceSnapshotCaptureRequest(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.Empty,
            Guid.NewGuid(),
            1,
            startUtc,
            startUtc.AddHours(1),
            "capture-provenance-check",
            null,
            SourceEntityTypeKey: "unknown.module.entity",
            SourceEntityId: Guid.NewGuid()
        );

        var withoutRegistry = new PriceSnapshotCaptureService(
            Substitute.For<IPriceQuoteRepository>(),
            Substitute.For<IPriceQuoteLineRepository>(),
            Substitute.For<IPriceSnapshotRepository>(),
            Substitute.For<IPriceSnapshotLineRepository>(),
            Substitute.For<IResourceRentalOfferingRepository>(),
            Substitute.For<IOfferingRepository>(),
            Substitute.For<ICatalogPricingUnitOfWork>(),
            Substitute.For<ILocalizer>(),
            Substitute.For<ILogger<PriceSnapshotCaptureService>>(),
            entityTypes: null
        );
        var registry = new EntityTypeRegistry();
        var withEmptyRegistry = new PriceSnapshotCaptureService(
            Substitute.For<IPriceQuoteRepository>(),
            Substitute.For<IPriceQuoteLineRepository>(),
            Substitute.For<IPriceSnapshotRepository>(),
            Substitute.For<IPriceSnapshotLineRepository>(),
            Substitute.For<IResourceRentalOfferingRepository>(),
            Substitute.For<IOfferingRepository>(),
            Substitute.For<ICatalogPricingUnitOfWork>(),
            Substitute.For<ILocalizer>(),
            Substitute.For<ILogger<PriceSnapshotCaptureService>>(),
            registry
        );

        var res1 = await withoutRegistry.CapturePendingAsync(request);
        var res2 = await withEmptyRegistry.CapturePendingAsync(request);

        Assert.True(res1.IsFailure);
        Assert.Equal(ErrorCodes.UnknownEntityType, res1.Error.Code);
        Assert.True(res2.IsFailure);
        Assert.Equal(ErrorCodes.UnknownEntityType, res2.Error.Code);
    }

    [Fact]
    public async Task CapturePending_SupportsNonVenueSnapshotWithProvenanceAndScope()
    {
        var tenantId = Guid.NewGuid();
        var quoteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var payerId = Guid.NewGuid();
        var commitmentId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var sourceId = Guid.NewGuid();
        var startUtc = DateTime.UtcNow.AddDays(1);
        var endUtc = startUtc.AddHours(2);

        var registry = new EntityTypeRegistry();
        new CatalogPricingEntityTypeCatalog().Register(registry);

        var quotes = Substitute.For<IPriceQuoteRepository>();
        var quoteLines = Substitute.For<IPriceQuoteLineRepository>();
        var snapshots = Substitute.For<IPriceSnapshotRepository>();
        var snapshotLines = Substitute.For<IPriceSnapshotLineRepository>();
        var rentals = Substitute.For<IResourceRentalOfferingRepository>();
        var offerings = Substitute.For<IOfferingRepository>();

        quotes
            .GetByIdAsync(quoteId, Arg.Any<CancellationToken>())
            .Returns(
                new PriceQuote
                {
                    Id = quoteId,
                    TenantId = tenantId,
                    OfferingId = offeringId,
                    SchedulableResourceId = null,
                    ContactId = payerId,
                    Quantity = 1,
                    RequestedStartUtc = startUtc,
                    RequestedEndUtc = endUtc,
                    CurrencyCode = "USD",
                    SubtotalAmount = 200m,
                    GrandTotal = 200m,
                    Status = PriceQuoteStatus.Active,
                    ExpiresAtUtc = DateTime.UtcNow.AddHours(1),
                    BranchId = branchId,
                }
            );
        offerings
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(
                new Offering
                {
                    Id = offeringId,
                    TenantId = tenantId,
                    Status = OfferingStatus.Published,
                    BranchId = branchId,
                    DefaultCurrencyCode = "USD",
                }
            );
        rentals
            .GetByOfferingIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns((ResourceRentalOffering?)null);
        quoteLines
            .GetByQuoteIdAsync(quoteId, Arg.Any<CancellationToken>())
            .Returns([
                new PriceQuoteLine
                {
                    Id = Guid.NewGuid(),
                    PriceQuoteId = quoteId,
                    Description = "Program fee",
                    LineType = PriceQuoteLineType.BaseCharge,
                    Amount = 200m,
                    SortOrder = 1,
                },
            ]);

        PriceSnapshot? saved = null;
        await snapshots.AddAsync(
            Arg.Do<PriceSnapshot>(s => saved = s),
            Arg.Any<CancellationToken>()
        );

        var service = new PriceSnapshotCaptureService(
            quotes,
            quoteLines,
            snapshots,
            snapshotLines,
            rentals,
            offerings,
            Substitute.For<ICatalogPricingUnitOfWork>(),
            Substitute.For<ILocalizer>(),
            Substitute.For<ILogger<PriceSnapshotCaptureService>>(),
            registry
        );

        var result = await service.CapturePendingAsync(
            new PriceSnapshotCaptureRequest(
                tenantId,
                quoteId,
                commitmentId,
                ResourceId: Guid.Empty,
                payerId,
                1,
                startUtc,
                endUtc,
                "generic-snapshot-key",
                Guid.NewGuid(),
                SourceEntityTypeKey: CatalogPricingEntityTypeCatalog.OfferingKey,
                SourceEntityId: sourceId
            )
        );

        result.IsSuccess.Should().BeTrue();
        saved.Should().NotBeNull();
        saved!.BranchId.Should().Be(branchId);
        saved.ResourceId.Should().Be(Guid.Empty);
        saved.SourceEntityTypeKey.Should().Be(CatalogPricingEntityTypeCatalog.OfferingKey);
        saved.SourceEntityId.Should().Be(sourceId);
    }

    [Fact]
    public async Task CapturePending_WhenCatalogPricingDisabled_FailsWithFeatureDisabledAndWritesNothing()
    {
        var tenantId = Guid.NewGuid();
        var startUtc = DateTime.UtcNow.AddDays(1);
        var snapshots = Substitute.For<IPriceSnapshotRepository>();
        var snapshotLines = Substitute.For<IPriceSnapshotLineRepository>();
        var unitOfWork = Substitute.For<ICatalogPricingUnitOfWork>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, "CatalogPricing.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        var service = new PriceSnapshotCaptureService(
            Substitute.For<IPriceQuoteRepository>(),
            Substitute.For<IPriceQuoteLineRepository>(),
            snapshots,
            snapshotLines,
            Substitute.For<IResourceRentalOfferingRepository>(),
            Substitute.For<IOfferingRepository>(),
            unitOfWork,
            Substitute.For<ILocalizer>(),
            Substitute.For<ILogger<PriceSnapshotCaptureService>>(),
            entityTypes: null,
            featureChecker: featureChecker
        );

        var result = await service.CapturePendingAsync(
            new PriceSnapshotCaptureRequest(
                tenantId,
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                1,
                startUtc,
                startUtc.AddHours(1),
                "disabled-capture-key",
                Guid.NewGuid()
            )
        );

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorCodes.FeatureDisabled, result.Error.Code);
        await snapshots
            .DidNotReceive()
            .AddAsync(Arg.Any<PriceSnapshot>(), Arg.Any<CancellationToken>());
        await snapshotLines
            .DidNotReceive()
            .AddAsync(Arg.Any<PriceSnapshotLine>(), Arg.Any<CancellationToken>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
