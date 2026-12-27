using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Domain.Enums;
using Core.Domain.Events;
using Finance.Application.Abstractions;
using Finance.Application.Commands;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Finance.Application.EventHandlers;

/// <summary>
/// Materializes the initial Finance receivable from the immutable CatalogPricing snapshot after
/// RSB has durably completed T06, gating side effects on <c>Finance.Enabled</c> and native
/// settlement mode so disabled or external commitments never create shadow receivables.
/// </summary>
public sealed partial class MaterializeReservationReceivableHandler
    : IDomainEventHandler<ReservationCommercialSnapshotBoundEvent>
{
    private const string ConsumerName = "finance.reservation-receivable.v1";

    private readonly ICustomerInvoiceRepository _invoices;
    private readonly ICustomerInvoiceLineRepository _lines;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ILogger<MaterializeReservationReceivableHandler> _logger;
    private readonly IPriceSnapshotFinanceReader? _priceSnapshots;
    private readonly IFeatureChecker? _featureChecker;

    [ActivatorUtilitiesConstructor]
    public MaterializeReservationReceivableHandler(
        ICustomerInvoiceRepository invoices,
        ICustomerInvoiceLineRepository lines,
        IFinanceUnitOfWork unitOfWork,
        ILogger<MaterializeReservationReceivableHandler> logger,
        IPriceSnapshotFinanceReader? priceSnapshots = null,
        IFeatureChecker? featureChecker = null
    )
    {
        _invoices = invoices;
        _lines = lines;
        _unitOfWork = unitOfWork;
        _logger = logger;
        _priceSnapshots = priceSnapshots;
        _featureChecker = featureChecker;
    }

    public MaterializeReservationReceivableHandler(
        ICustomerInvoiceRepository invoices,
        ICustomerInvoiceLineRepository lines,
        IFinanceUnitOfWork unitOfWork,
        IPriceSnapshotFinanceReader? priceSnapshots,
        ILogger<MaterializeReservationReceivableHandler> logger,
        IFeatureChecker? featureChecker = null
    )
        : this(invoices, lines, unitOfWork, logger, priceSnapshots, featureChecker) { }

    public async Task Handle(
        DomainEventNotification<ReservationCommercialSnapshotBoundEvent> notification,
        CancellationToken ct
    )
    {
        var @event = notification.Event;
        if (
            _featureChecker is not null
            && !await _featureChecker.IsEnabledAsync(@event.TenantId, "Finance.Enabled", ct)
        )
        {
            _logger.LogDebug(
                "Finance.Enabled is disabled for tenant {TenantId}; skipping receivable materialization for reservation {ReservationId}.",
                @event.TenantId,
                @event.ReservationId
            );
            return;
        }

        if (@event.SettlementMode != CommercialSettlementMode.NativeFinance)
        {
            _logger.LogDebug(
                "Reservation {ReservationId} uses settlement mode {SettlementMode}; skipping native Finance receivable materialization.",
                @event.ReservationId,
                @event.SettlementMode
            );
            return;
        }

        if (_priceSnapshots is null)
        {
            _logger.LogWarning(
                "CatalogPricing snapshot reader is unavailable; skipping receivable materialization for reservation {ReservationId} with 0 DB writes.",
                @event.ReservationId
            );
            return;
        }

        if (await _unitOfWork.HasConsumedEventAsync(@event.EventId, ConsumerName, ct))
        {
            _logger.LogDebug(
                "Reservation receivable event receipt already exists; skipping delivery."
            );
            return;
        }

        var existing = await _invoices.GetByReservationIdForTenantAsync(
            @event.TenantId,
            @event.ReservationId,
            ct
        );
        if (existing is not null)
        {
            if (
                existing.PriceSnapshotId != @event.PriceSnapshotId
                || existing.PayerContactId != @event.PayerContactId
                || existing.SchedulableResourceId != @event.SchedulableResourceId
                || existing.FacilityResourceProfileId != @event.FacilityResourceProfileId
            )
            {
                throw new InvalidOperationException(
                    $"Existing Finance invoice {existing.Id} conflicts with the commercial snapshot event for reservation {@event.ReservationId}."
                );
            }

            _unitOfWork.RecordConsumedEvent(@event.EventId, ConsumerName);
            await _unitOfWork.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Finance receivable materialization replay ignored. TenantId={TenantId} ReservationId={ReservationId} InvoiceId={InvoiceId}",
                @event.TenantId,
                @event.ReservationId,
                existing.Id
            );
            return;
        }

        var snapshotResult = await _priceSnapshots.GetConfirmedDetailAsync(
            @event.TenantId,
            @event.PriceSnapshotId,
            ct
        );
        if (!snapshotResult.IsSuccess)
        {
            throw new InvalidOperationException(
                $"Bound commercial snapshot {@event.PriceSnapshotId} was unavailable while materializing reservation {@event.ReservationId}. Code={snapshotResult.Error.Code}"
            );
        }

        var snapshot = snapshotResult.Value;
        if (
            snapshot.Summary.ReservationId != @event.ReservationId
            || snapshot.Summary.ResourceId != @event.SchedulableResourceId
            || snapshot.Summary.PayerContactId != @event.PayerContactId
            || !snapshot.Summary.IsBound
            || snapshot.Lines.Count == 0
            || snapshot.Lines.Sum(line => line.Amount) != snapshot.Summary.GrandTotal
        )
        {
            throw new InvalidOperationException(
                $"Commercial snapshot {@event.PriceSnapshotId} does not match its confirmed reservation event or is internally inconsistent."
            );
        }

        var branchId = @event.BranchId ?? snapshot.Summary.BranchId;
        var siteId = @event.SiteId ?? snapshot.Summary.SiteId;
        var departmentId = @event.DepartmentId ?? snapshot.Summary.DepartmentId;
        var profileId =
            @event.FacilityResourceProfileId != Guid.Empty
                ? @event.FacilityResourceProfileId
                : snapshot.Summary.FacilityResourceProfileId;
        var sourceEntityTypeKey = snapshot.Summary.SourceEntityTypeKey ?? "venue.reservation";
        var sourceEntityId = snapshot.Summary.SourceEntityId ?? @event.ReservationId;
        var scopeLevel = FinanceHandlerSupport.ResolveEffectiveScopeLevel(
            OperationalScopeLevel.Tenant,
            branchId,
            siteId,
            departmentId,
            profileId
        );

        var invoice = new CustomerInvoice
        {
            Id = Guid.NewGuid(),
            TenantId = @event.TenantId,
            InvoiceNumber = await FinanceHandlerSupport.GenerateInvoiceNumberAsync(_invoices, ct),
            Status = InvoiceStatus.Issued,
            CustomerContactId = @event.CustomerContactId,
            PayerContactId = @event.PayerContactId,
            ReservationId = @event.ReservationId,
            PriceSnapshotId = @event.PriceSnapshotId,
            SchedulableResourceId = @event.SchedulableResourceId,
            FacilityResourceProfileId = profileId,
            ScopeLevel = scopeLevel,
            BranchId = branchId,
            SiteId = siteId,
            DepartmentId = departmentId,
            SourceEntityTypeKey = sourceEntityTypeKey,
            SourceEntityId = sourceEntityId,
            CurrencyCode = snapshot.Summary.CurrencyCode,
            SubtotalAmount = snapshot.SubtotalAmount,
            DiscountAmount = snapshot.DiscountAmount,
            TaxAmount = snapshot.TaxAmount,
            TotalAmount = snapshot.Summary.GrandTotal,
            PaidAmount = 0m,
            IssuedAtUtc = DateTime.UtcNow,
            Source = "ResourceSchedulingBooking.T06",
            SourceReference = @event.PriceSnapshotId.ToString("N"),
        };

        await _invoices.AddAsync(invoice, ct);
        foreach (var sourceLine in snapshot.Lines.OrderBy(line => line.SortOrder))
        {
            var line = ToInvoiceLine(
                sourceLine,
                invoice,
                @event.TenantId,
                scopeLevel,
                branchId,
                siteId,
                departmentId,
                profileId,
                sourceEntityTypeKey,
                sourceEntityId
            );
            await _lines.AddAsync(line, ct);
        }

        _unitOfWork.RecordConsumedEvent(@event.EventId, ConsumerName);
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Finance receivable materialized from confirmed booking snapshot. TenantId={TenantId} ReservationId={ReservationId} SnapshotId={SnapshotId} InvoiceId={InvoiceId} Currency={Currency} TotalAmount={TotalAmount}",
            @event.TenantId,
            @event.ReservationId,
            @event.PriceSnapshotId,
            invoice.Id,
            invoice.CurrencyCode,
            invoice.TotalAmount
        );
    }
}
