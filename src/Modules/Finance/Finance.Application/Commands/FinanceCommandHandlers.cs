using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Application.Authorization;
using Finance.Application.DTOs;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Finance.Application.Commands;

/// <summary>
/// Creates a Finance-owned receivable. It accepts only stable references to Booking and Pricing;
/// neither foreign module is queried through persistence from Finance.
/// </summary>
public sealed class IssueCustomerInvoiceCommandHandler
    : IRequestHandler<IssueCustomerInvoiceCommand, Result<string>>
{
    private const string Permission = "finance.receivables.create";

    private readonly ICustomerInvoiceRepository _invoices;
    private readonly ICustomerInvoiceLineRepository _lines;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly IPartyReader _parties;
    private readonly IPriceSnapshotFinanceReader _priceSnapshots;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ILocalizer _l;
    private readonly ILogger<IssueCustomerInvoiceCommandHandler> _logger;

    public IssueCustomerInvoiceCommandHandler(
        ICustomerInvoiceRepository invoices,
        ICustomerInvoiceLineRepository lines,
        IFinanceUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IPartyReader parties,
        IPriceSnapshotFinanceReader priceSnapshots,
        FinanceOperationalScopeGuard scope,
        ILocalizer localizer,
        ILogger<IssueCustomerInvoiceCommandHandler> logger
    )
    {
        _invoices = invoices;
        _lines = lines;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _ids = ids;
        _parties = parties;
        _priceSnapshots = priceSnapshots;
        _scope = scope;
        _l = localizer;
        _logger = logger;
    }

    public async Task<Result<string>> Handle(
        IssueCustomerInvoiceCommand request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, Permission, _l);
        if (!tenant.IsSuccess)
            return tenant.Error;

        var customer = await FinanceHandlerSupport.ResolvePartyAsync(
            tenant.Value,
            request.CustomerPartyId,
            _ids,
            _parties,
            _l,
            ct
        );
        if (!customer.IsSuccess)
            return customer.Error;

        var payer = await FinanceHandlerSupport.ResolvePartyAsync(
            tenant.Value,
            request.PayerPartyId,
            _ids,
            _parties,
            _l,
            ct
        );
        if (!payer.IsSuccess)
            return payer.Error;

        var references = FinanceHandlerSupport.ResolveReferences(
            request.ReservationId,
            request.PriceSnapshotId,
            request.SchedulableResourceId,
            request.FacilityResourceProfileId,
            _ids,
            _l
        );
        if (!references.IsSuccess)
            return references.Error;

        if (
            references.Value.SchedulableResourceId.HasValue
            && !references.Value.FacilityResourceProfileId.HasValue
        )
            return Error.Validation(ErrorCodes.Required, _l["finance.resourceProfileRequired"]);

        var scopeResult = await _scope.EnsureCanAccessAsync(
            tenant.Value,
            references.Value.FacilityResourceProfileId,
            ct
        );
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        var currency = FinanceHandlerSupport.NormalizeCurrency(request.CurrencyCode, _l);
        if (!currency.IsSuccess)
            return currency.Error;

        var calculatedLines = FinanceHandlerSupport.CalculateLines(request.Lines, _ids, _l);
        if (!calculatedLines.IsSuccess)
            return calculatedLines.Error;

        if (
            FinanceHandlerSupport.Exceeds(request.Source, 100)
            || FinanceHandlerSupport.Exceeds(request.SourceReference, 200)
            || FinanceHandlerSupport.Exceeds(request.IdempotencyKey, 120)
        )
        {
            return Error.Validation(ErrorCodes.Range, _l["finance.sourceReferenceInvalid"]);
        }

        var totals = FinanceHandlerSupport.CalculateTotals(calculatedLines.Value);
        if (
            !FinanceHandlerSupport.FitsFinanceDecimalStorage(totals.Subtotal)
            || !FinanceHandlerSupport.FitsFinanceDecimalStorage(totals.Discount)
            || !FinanceHandlerSupport.FitsFinanceDecimalStorage(totals.Tax)
            || !FinanceHandlerSupport.FitsFinanceDecimalStorage(totals.Total)
        )
        {
            return Error.Validation(ErrorCodes.Range, _l["finance.invoiceLineInvalid"]);
        }

        if (references.Value.PriceSnapshotId.HasValue)
        {
            var snapshot = await _priceSnapshots.GetConfirmedAsync(
                tenant.Value,
                references.Value.PriceSnapshotId.Value,
                ct
            );
            if (
                !snapshot.IsSuccess
                || snapshot.Value.PayerPartyId != payer.Value
                || snapshot.Value.CurrencyCode != currency.Value
                || snapshot.Value.GrandTotal != totals.Total
                || (
                    references.Value.ReservationId.HasValue
                    && snapshot.Value.ReservationId != references.Value.ReservationId.Value
                )
                || (
                    references.Value.SchedulableResourceId.HasValue
                    && snapshot.Value.ResourceId != references.Value.SchedulableResourceId.Value
                )
            )
            {
                return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.snapshotMismatch"]);
            }
        }

        var normalizedIdempotencyKey = FinanceHandlerSupport.NormalizeOptional(
            request.IdempotencyKey,
            120
        );
        var effectiveSourceReference =
            normalizedIdempotencyKey
            ?? FinanceHandlerSupport.NormalizeOptional(request.SourceReference, 200);

        if (normalizedIdempotencyKey is not null)
        {
            var existingList = await _invoices.FindAsync(
                i => i.TenantId == tenant.Value && i.SourceReference == normalizedIdempotencyKey,
                ct
            );
            var existing = existingList.Count > 0 ? existingList[0] : null;
            if (existing is not null)
            {
                if (
                    existing.CustomerPartyId != customer.Value
                    || existing.PayerPartyId != payer.Value
                    || !string.Equals(
                        existing.CurrencyCode,
                        currency.Value,
                        StringComparison.OrdinalIgnoreCase
                    )
                    || existing.TotalAmount != totals.Total
                    || existing.ReservationId != references.Value.ReservationId
                )
                {
                    return Error.Conflict(
                        ErrorCodes.OperationConflict,
                        _l["finance.paymentIdempotencyConflict"]
                    );
                }

                return Result.Replay(_ids.Encrypt(existing.Id));
            }
        }

        var invoice = new CustomerInvoice
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.Value,
            InvoiceNumber = await FinanceHandlerSupport.GenerateInvoiceNumberAsync(_invoices, ct),
            Status = InvoiceStatus.Issued,
            CustomerPartyId = customer.Value,
            PayerPartyId = payer.Value,
            ReservationId = references.Value.ReservationId,
            PriceSnapshotId = references.Value.PriceSnapshotId,
            SchedulableResourceId = references.Value.SchedulableResourceId,
            FacilityResourceProfileId = references.Value.FacilityResourceProfileId,
            CurrencyCode = currency.Value,
            SubtotalAmount = totals.Subtotal,
            DiscountAmount = totals.Discount,
            TaxAmount = totals.Tax,
            TotalAmount = totals.Total,
            PaidAmount = 0m,
            IssuedAtUtc = DateTime.UtcNow,
            DueAtUtc = request.DueAtUtc,
            Source = FinanceHandlerSupport.NormalizeOptional(request.Source, 100),
            SourceReference = effectiveSourceReference,
        };

        await _invoices.AddAsync(invoice, ct);
        for (var index = 0; index < calculatedLines.Value.Count; index++)
        {
            var line = calculatedLines.Value[index];
            await _lines.AddAsync(
                new CustomerInvoiceLine
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenant.Value,
                    InvoiceId = invoice.Id,
                    Description = line.Description,
                    LineType = line.LineType,
                    Quantity = line.Quantity,
                    UnitAmount = line.UnitAmount,
                    DiscountAmount = line.DiscountAmount,
                    TaxAmount = line.TaxAmount,
                    TotalAmount = line.TotalAmount,
                    SortOrder = index + 1,
                    PriceSnapshotLineId = line.PriceSnapshotLineId,
                },
                ct
            );
        }

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception)
            when (_unitOfWork.IsUniqueConstraintViolation(
                    exception,
                    FinanceUniqueConstraint.CustomerInvoiceNumber
                )
            )
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l["finance.invoiceNumberConflict"]);
        }
        catch (DbUpdateException exception)
            when (_unitOfWork.IsUniqueConstraintViolation(
                    exception,
                    FinanceUniqueConstraint.CustomerInvoiceReservation
                )
            )
        {
            if (normalizedIdempotencyKey is not null)
            {
                var racedList = await _invoices.FindAsync(
                    i =>
                        i.TenantId == tenant.Value && i.SourceReference == normalizedIdempotencyKey,
                    ct
                );
                var raced = racedList.Count > 0 ? racedList[0] : null;
                if (
                    raced is not null
                    && raced.CustomerPartyId == customer.Value
                    && raced.PayerPartyId == payer.Value
                    && string.Equals(
                        raced.CurrencyCode,
                        currency.Value,
                        StringComparison.OrdinalIgnoreCase
                    )
                    && raced.TotalAmount == totals.Total
                    && raced.ReservationId == references.Value.ReservationId
                )
                {
                    return Result.Replay(_ids.Encrypt(raced.Id));
                }
            }

            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["finance.reservationInvoiceConflict"]
            );
        }

        _logger.LogInformation(
            "Finance invoice issued. InvoiceId={InvoiceId} TenantId={TenantId} ReservationId={ReservationId} PriceSnapshotId={PriceSnapshotId} Currency={Currency} TotalAmount={TotalAmount}",
            invoice.Id,
            tenant.Value,
            invoice.ReservationId,
            invoice.PriceSnapshotId,
            invoice.CurrencyCode,
            invoice.TotalAmount
        );

        return _ids.Encrypt(invoice.Id);
    }
}

/// <summary>Records a manual or external payment fact; no gateway capture or settlement is implied.</summary>
/// <summary>
/// Represents the RecordExternalPaymentCommandHandler type.
/// </summary>
public sealed class RecordExternalPaymentCommandHandler
    : IRequestHandler<RecordExternalPaymentCommand, Result<RecordedPaymentResponse>>
{
    private const string Permission = "finance.payments.create";

    private readonly IRecordedPaymentRepository _payments;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly IPartyReader _parties;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ILocalizer _l;
    private readonly ILogger<RecordExternalPaymentCommandHandler> _logger;

    public RecordExternalPaymentCommandHandler(
        IRecordedPaymentRepository payments,
        IFinanceUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        IPartyReader parties,
        FinanceOperationalScopeGuard scope,
        ILocalizer localizer,
        ILogger<RecordExternalPaymentCommandHandler> logger
    )
    {
        _payments = payments;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _ids = ids;
        _parties = parties;
        _scope = scope;
        _l = localizer;
        _logger = logger;
    }

    public async Task<Result<RecordedPaymentResponse>> Handle(
        RecordExternalPaymentCommand request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, Permission, _l);
        if (!tenant.IsSuccess)
            return tenant.Error;
        if (!_currentUser.Id.HasValue)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["finance.actorRequired"]);

        var idempotencyKey = FinanceHandlerSupport.NormalizeIdempotencyKey(
            request.IdempotencyKey,
            _l
        );
        if (!idempotencyKey.IsSuccess)
            return idempotencyKey.Error;
        if (request.Amount <= 0m)
            return Error.Validation(ErrorCodes.Range, _l["finance.paymentAmountPositive"]);
        if (!FinanceHandlerSupport.FitsFinanceDecimalStorage(request.Amount))
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.amountPrecisionInvalid"]);

        var existing = await _payments.GetByIdempotencyKeyAsync(idempotencyKey.Value, ct);

        var payer = await FinanceHandlerSupport.ResolvePartyAsync(
            tenant.Value,
            request.PayerPartyId,
            _ids,
            _parties,
            _l,
            ct
        );
        if (!payer.IsSuccess)
            return payer.Error;

        var references = FinanceHandlerSupport.ResolveReferences(
            reservationId: request.ReservationId,
            priceSnapshotId: null,
            schedulableResourceId: request.SchedulableResourceId,
            facilityResourceProfileId: request.FacilityResourceProfileId,
            ids: _ids,
            l: _l
        );
        if (!references.IsSuccess)
            return references.Error;

        if (
            references.Value.SchedulableResourceId.HasValue
            && !references.Value.FacilityResourceProfileId.HasValue
        )
            return Error.Validation(ErrorCodes.Required, _l["finance.resourceProfileRequired"]);

        var scopeResult = await _scope.EnsureCanAccessAsync(
            tenant.Value,
            references.Value.FacilityResourceProfileId,
            ct
        );
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        var currency = FinanceHandlerSupport.NormalizeCurrency(request.CurrencyCode, _l);
        if (!currency.IsSuccess)
            return currency.Error;
        if (!Enum.IsDefined(request.Method))
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.paymentMethodInvalid"]);
        if (
            FinanceHandlerSupport.Exceeds(request.ExternalReference, 200)
            || FinanceHandlerSupport.Exceeds(request.Reason, 500)
        )
            return Error.Validation(ErrorCodes.MaxLength, _l["finance.textTooLong"]);

        var externalReference = FinanceHandlerSupport.NormalizeOptional(
            request.ExternalReference,
            200
        );
        var reason = FinanceHandlerSupport.NormalizeOptional(request.Reason, 500);
        if (existing is not null)
        {
            if (
                !FinanceHandlerSupport.PaymentIntentMatches(
                    existing,
                    payer.Value,
                    references.Value.ReservationId,
                    references.Value.SchedulableResourceId,
                    references.Value.FacilityResourceProfileId,
                    request.Method,
                    currency.Value,
                    request.Amount,
                    externalReference,
                    reason
                )
            )
            {
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["finance.paymentIdempotencyConflict"]
                );
            }

            return FinanceResponseMapper.ToPayment(existing, _ids, wasIdempotentReplay: true);
        }

        var payment = new RecordedPayment
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.Value,
            PaymentNumber = await FinanceHandlerSupport.GeneratePaymentNumberAsync(_payments, ct),
            Status = PaymentStatus.Recorded,
            Method = request.Method,
            CurrencyCode = currency.Value,
            Amount = request.Amount,
            AllocatedAmount = 0m,
            PayerPartyId = payer.Value,
            ReservationId = references.Value.ReservationId,
            SchedulableResourceId = references.Value.SchedulableResourceId,
            FacilityResourceProfileId = references.Value.FacilityResourceProfileId,
            RecordedAtUtc = DateTime.UtcNow,
            RecordedByActorId = _currentUser.Id.Value,
            IdempotencyKey = idempotencyKey.Value,
            ExternalReference = externalReference,
            Reason = reason,
        };

        await _payments.AddAsync(payment, ct);
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception)
            when (_unitOfWork.IsUniqueConstraintViolation(
                    exception,
                    FinanceUniqueConstraint.RecordedPaymentIdempotencyKey
                )
            )
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            var replay = await _payments.GetByIdempotencyKeyAsync(idempotencyKey.Value, ct);
            if (replay is null)
                throw;

            if (
                !FinanceHandlerSupport.PaymentIntentMatches(
                    replay,
                    payer.Value,
                    references.Value.ReservationId,
                    references.Value.SchedulableResourceId,
                    references.Value.FacilityResourceProfileId,
                    request.Method,
                    currency.Value,
                    request.Amount,
                    externalReference,
                    reason
                )
            )
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["finance.paymentIdempotencyConflict"]
                );

            return FinanceResponseMapper.ToPayment(replay, _ids, wasIdempotentReplay: true);
        }
        catch (Exception)
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            throw;
        }

        _logger.LogInformation(
            "Finance payment recorded. PaymentId={PaymentId} TenantId={TenantId} ReservationId={ReservationId} Currency={Currency} Amount={Amount} Method={Method}",
            payment.Id,
            tenant.Value,
            payment.ReservationId,
            payment.CurrencyCode,
            payment.Amount,
            payment.Method
        );

        return FinanceResponseMapper.ToPayment(payment, _ids);
    }
}

/// <summary>Allocates a recorded payment against a receivable with one idempotency key per allocation.</summary>
/// <summary>
/// Represents the AllocatePaymentCommandHandler type.
/// </summary>
public sealed class AllocatePaymentCommandHandler
    : IRequestHandler<AllocatePaymentCommand, Result<PaymentAllocationResponse>>
{
    private const string Permission = "finance.payment-allocations.update";

    private readonly IRecordedPaymentRepository _payments;
    private readonly ICustomerInvoiceRepository _invoices;
    private readonly IPaymentAllocationRepository _allocations;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ILocalizer _l;
    private readonly ILogger<AllocatePaymentCommandHandler> _logger;

    public AllocatePaymentCommandHandler(
        IRecordedPaymentRepository payments,
        ICustomerInvoiceRepository invoices,
        IPaymentAllocationRepository allocations,
        IFinanceUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        FinanceOperationalScopeGuard scope,
        ILocalizer localizer,
        ILogger<AllocatePaymentCommandHandler> logger
    )
    {
        _payments = payments;
        _invoices = invoices;
        _allocations = allocations;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _ids = ids;
        _scope = scope;
        _l = localizer;
        _logger = logger;
    }

    public async Task<Result<PaymentAllocationResponse>> Handle(
        AllocatePaymentCommand request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, Permission, _l);
        if (!tenant.IsSuccess)
            return tenant.Error;

        var idempotencyKey = FinanceHandlerSupport.NormalizeIdempotencyKey(
            request.IdempotencyKey,
            _l
        );
        if (!idempotencyKey.IsSuccess)
            return idempotencyKey.Error;
        if (request.Amount <= 0m)
            return Error.Validation(ErrorCodes.Range, _l["finance.allocationAmountPositive"]);
        if (!FinanceHandlerSupport.FitsFinanceDecimalStorage(request.Amount))
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.amountPrecisionInvalid"]);

        var paymentId = FinanceHandlerSupport.ResolveRequiredId(request.PaymentId, _ids, _l);
        if (!paymentId.IsSuccess)
            return paymentId.Error;
        var invoiceId = FinanceHandlerSupport.ResolveRequiredId(request.InvoiceId, _ids, _l);
        if (!invoiceId.IsSuccess)
            return invoiceId.Error;

        var payment = await _payments.GetByIdAsync(paymentId.Value, ct);
        var invoice = await _invoices.GetByIdAsync(invoiceId.Value, ct);
        if (payment is null || invoice is null || payment.IsDeleted || invoice.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.recordNotFound"]);

        var invoiceScope = await _scope.EnsureCanAccessAsync(
            tenant.Value,
            invoice.FacilityResourceProfileId,
            ct
        );
        if (!invoiceScope.IsSuccess)
            return invoiceScope.Error;
        var paymentScope = await _scope.EnsureCanAccessAsync(
            tenant.Value,
            payment.FacilityResourceProfileId,
            ct
        );
        if (!paymentScope.IsSuccess)
            return paymentScope.Error;

        var existing = await _allocations.GetByIdempotencyKeyAsync(idempotencyKey.Value, ct);
        if (existing is not null)
        {
            if (
                existing.PaymentId != payment.Id
                || existing.InvoiceId != invoice.Id
                || existing.Amount != request.Amount
            )
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["finance.allocationConflict"]
                );

            return FinanceResponseMapper.ToAllocation(existing, _ids, wasIdempotentReplay: true);
        }

        if (payment.Status == PaymentStatus.Voided || invoice.Status == InvoiceStatus.Voided)
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["finance.voidedRecordCannotAllocate"]
            );
        if (
            !string.Equals(
                payment.CurrencyCode,
                invoice.CurrencyCode,
                StringComparison.OrdinalIgnoreCase
            )
        )
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.currencyMismatch"]);
        if (payment.PayerPartyId != invoice.PayerPartyId)
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.payerMismatch"]);
        if (
            payment.ReservationId.HasValue
            && invoice.ReservationId.HasValue
            && payment.ReservationId != invoice.ReservationId
        )
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.reservationMismatch"]);
        if (
            payment.FacilityResourceProfileId.HasValue
            && invoice.FacilityResourceProfileId.HasValue
            && payment.FacilityResourceProfileId != invoice.FacilityResourceProfileId
        )
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["finance.resourceProfileMismatch"]
            );
        if (
            request.Amount > payment.UnallocatedAmount
            || request.Amount > invoice.OutstandingAmount
        )
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["finance.allocationExceedsBalance"]
            );

        var allocation = new PaymentAllocation
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.Value,
            PaymentId = payment.Id,
            InvoiceId = invoice.Id,
            Amount = request.Amount,
            AllocatedAtUtc = DateTime.UtcNow,
            IdempotencyKey = idempotencyKey.Value,
        };

        payment.AllocatedAmount += request.Amount;
        payment.Status =
            payment.UnallocatedAmount == 0m
                ? PaymentStatus.Allocated
                : PaymentStatus.PartiallyAllocated;
        payment.Version++;

        invoice.PaidAmount += request.Amount;
        invoice.RefreshSettlementStatus();
        invoice.Version++;

        await _allocations.AddAsync(allocation, ct);
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // A concurrent request with the same business key may have committed the allocation
            // before the payment/invoice row-version update lost. Resolve that winner using the
            // same complete payload comparison as the pre-save and unique-index replay paths.
            // SaveChanges leaves failed entities tracked, so clear this request's pending state
            // before returning a replay or allowing the scoped Finance context to be reused.
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            var replay = await _allocations.GetByIdempotencyKeyAsync(idempotencyKey.Value, ct);
            if (replay is not null)
            {
                if (
                    replay.PaymentId == payment.Id
                    && replay.InvoiceId == invoice.Id
                    && replay.Amount == request.Amount
                )
                    return FinanceResponseMapper.ToAllocation(
                        replay,
                        _ids,
                        wasIdempotentReplay: true
                    );

                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["finance.allocationConflict"]
                );
            }

            return Error.Conflict(ErrorCodes.ConcurrencyConflict, _l["finance.allocationStale"]);
        }
        catch (DbUpdateException exception)
            when (_unitOfWork.IsUniqueConstraintViolation(
                    exception,
                    FinanceUniqueConstraint.PaymentAllocationIdempotencyKey
                )
            )
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            var replay = await _allocations.GetByIdempotencyKeyAsync(idempotencyKey.Value, ct);
            if (
                replay is not null
                && replay.PaymentId == payment.Id
                && replay.InvoiceId == invoice.Id
                && replay.Amount == request.Amount
            )
                return FinanceResponseMapper.ToAllocation(replay, _ids, wasIdempotentReplay: true);

            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.allocationConflict"]);
        }
        catch (Exception)
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            throw;
        }

        _logger.LogInformation(
            "Finance payment allocated. AllocationId={AllocationId} TenantId={TenantId} PaymentId={PaymentId} InvoiceId={InvoiceId} Amount={Amount}",
            allocation.Id,
            tenant.Value,
            payment.Id,
            invoice.Id,
            allocation.Amount
        );

        return FinanceResponseMapper.ToAllocation(allocation, _ids);
    }
}

/// <summary>
/// Issues an auditable acknowledgement for an already-recorded payment. It does not capture,
/// settle, or otherwise process money.
/// </summary>
public sealed class IssuePaymentReceiptCommandHandler
    : IRequestHandler<IssuePaymentReceiptCommand, Result<PaymentReceiptResponse>>
{
    private const string Permission = "finance.receipts.create";

    private readonly IRecordedPaymentRepository _payments;
    private readonly IPaymentReceiptRepository _receipts;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ILocalizer _l;
    private readonly ILogger<IssuePaymentReceiptCommandHandler> _logger;

    public IssuePaymentReceiptCommandHandler(
        IRecordedPaymentRepository payments,
        IPaymentReceiptRepository receipts,
        IFinanceUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        FinanceOperationalScopeGuard scope,
        ILocalizer localizer,
        ILogger<IssuePaymentReceiptCommandHandler> logger
    )
    {
        _payments = payments;
        _receipts = receipts;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _ids = ids;
        _scope = scope;
        _l = localizer;
        _logger = logger;
    }

    public async Task<Result<PaymentReceiptResponse>> Handle(
        IssuePaymentReceiptCommand request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, Permission, _l);
        if (!tenant.IsSuccess)
            return tenant.Error;
        if (!_currentUser.Id.HasValue)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["finance.actorRequired"]);

        var paymentId = FinanceHandlerSupport.ResolveRequiredId(request.PaymentId, _ids, _l);
        if (!paymentId.IsSuccess)
            return paymentId.Error;
        var idempotencyKey = FinanceHandlerSupport.NormalizeIdempotencyKey(
            request.IdempotencyKey,
            _l
        );
        if (!idempotencyKey.IsSuccess)
            return idempotencyKey.Error;
        if (FinanceHandlerSupport.Exceeds(request.Notes, 500))
            return Error.Validation(ErrorCodes.MaxLength, _l["finance.textTooLong"]);

        var payment = await _payments.GetByIdAsync(paymentId.Value, ct);
        if (payment is null || payment.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.recordNotFound"]);

        var scopeResult = await _scope.EnsureCanAccessAsync(
            tenant.Value,
            payment.FacilityResourceProfileId,
            ct
        );
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        var notes = FinanceHandlerSupport.NormalizeOptional(request.Notes, 500);
        var existing = await _receipts.GetByIdempotencyKeyAsync(idempotencyKey.Value, ct);
        if (existing is not null)
        {
            if (
                existing.RecordedPaymentId != payment.Id
                || !string.Equals(existing.AcknowledgementNotes, notes, StringComparison.Ordinal)
            )
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["finance.receiptIdempotencyConflict"]
                );

            return FinanceResponseMapper.ToReceipt(existing, _ids, wasIdempotentReplay: true);
        }

        if (payment.Status == PaymentStatus.Voided)
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["finance.voidedRecordCannotReceipt"]
            );

        var receipt = new PaymentReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.Value,
            RecordedPaymentId = payment.Id,
            ReceiptNumber = await FinanceHandlerSupport.GenerateReceiptNumberAsync(_receipts, ct),
            IdempotencyKey = idempotencyKey.Value,
            IssuedAtUtc = DateTime.UtcNow,
            IssuedByActorId = _currentUser.Id.Value,
            AcknowledgementNotes = notes,
        };

        await _receipts.AddAsync(receipt, ct);
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception)
            when (_unitOfWork.IsUniqueConstraintViolation(
                    exception,
                    FinanceUniqueConstraint.PaymentReceiptIdempotencyKey
                )
            )
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            var replay = await _receipts.GetByIdempotencyKeyAsync(idempotencyKey.Value, ct);
            if (replay is null)
                throw;

            if (
                replay.RecordedPaymentId != payment.Id
                || !string.Equals(replay.AcknowledgementNotes, notes, StringComparison.Ordinal)
            )
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["finance.receiptIdempotencyConflict"]
                );

            return FinanceResponseMapper.ToReceipt(replay, _ids, wasIdempotentReplay: true);
        }
        catch (Exception)
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            throw;
        }

        _logger.LogInformation(
            "Finance payment receipt issued. ReceiptId={ReceiptId} PaymentId={PaymentId} TenantId={TenantId}",
            receipt.Id,
            payment.Id,
            tenant.Value
        );

        return FinanceResponseMapper.ToReceipt(receipt, _ids);
    }
}

/// <summary>
/// Records an explicit Finance correction. The original payment and allocation rows remain
/// immutable; only materialized payment/invoice settlement balances are adjusted atomically.
/// </summary>
public sealed class RefundPaymentCommandHandler
    : IRequestHandler<RefundPaymentCommand, Result<PaymentRefundResponse>>
{
    private const string Permission = "finance.refunds.approve";

    private readonly IRecordedPaymentRepository _payments;
    private readonly ICustomerInvoiceRepository _invoices;
    private readonly IPaymentAllocationRepository _allocations;
    private readonly IPaymentRefundRepository _refunds;
    private readonly IFinanceUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly FinanceOperationalScopeGuard _scope;
    private readonly ILocalizer _l;
    private readonly ILogger<RefundPaymentCommandHandler> _logger;

    public RefundPaymentCommandHandler(
        IRecordedPaymentRepository payments,
        ICustomerInvoiceRepository invoices,
        IPaymentAllocationRepository allocations,
        IPaymentRefundRepository refunds,
        IFinanceUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        FinanceOperationalScopeGuard scope,
        ILocalizer localizer,
        ILogger<RefundPaymentCommandHandler> logger
    )
    {
        _payments = payments;
        _invoices = invoices;
        _allocations = allocations;
        _refunds = refunds;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _ids = ids;
        _scope = scope;
        _l = localizer;
        _logger = logger;
    }

    public async Task<Result<PaymentRefundResponse>> Handle(
        RefundPaymentCommand request,
        CancellationToken ct
    )
    {
        var tenant = FinanceHandlerSupport.RequireTenantAndPermission(_currentUser, Permission, _l);
        if (!tenant.IsSuccess)
            return tenant.Error;
        if (!_currentUser.Id.HasValue)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["finance.actorRequired"]);

        var paymentId = FinanceHandlerSupport.ResolveRequiredId(request.PaymentId, _ids, _l);
        if (!paymentId.IsSuccess)
            return paymentId.Error;
        var invoiceId = FinanceHandlerSupport.ResolveRequiredId(request.InvoiceId, _ids, _l);
        if (!invoiceId.IsSuccess)
            return invoiceId.Error;
        var idempotencyKey = FinanceHandlerSupport.NormalizeIdempotencyKey(
            request.IdempotencyKey,
            _l
        );
        if (!idempotencyKey.IsSuccess)
            return idempotencyKey.Error;
        if (request.Amount <= 0m)
            return Error.Validation(ErrorCodes.Range, _l["finance.refundAmountPositive"]);
        if (!FinanceHandlerSupport.FitsFinanceDecimalStorage(request.Amount))
            return Error.Validation(ErrorCodes.InvalidFormat, _l["finance.amountPrecisionInvalid"]);
        if (
            string.IsNullOrWhiteSpace(request.Reason)
            || FinanceHandlerSupport.Exceeds(request.Reason, 500)
            || FinanceHandlerSupport.Exceeds(request.ExternalReference, 200)
        )
        {
            return Error.Validation(ErrorCodes.Required, _l["finance.refundDetailsInvalid"]);
        }

        var payment = await _payments.GetByIdAsync(paymentId.Value, ct);
        var invoice = await _invoices.GetByIdAsync(invoiceId.Value, ct);
        if (payment is null || invoice is null || payment.IsDeleted || invoice.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.recordNotFound"]);

        var invoiceScope = await _scope.EnsureCanAccessAsync(
            tenant.Value,
            invoice.FacilityResourceProfileId,
            ct
        );
        if (!invoiceScope.IsSuccess)
            return invoiceScope.Error;
        var paymentScope = await _scope.EnsureCanAccessAsync(
            tenant.Value,
            payment.FacilityResourceProfileId,
            ct
        );
        if (!paymentScope.IsSuccess)
            return paymentScope.Error;

        var reason = request.Reason.Trim();
        var externalReference = FinanceHandlerSupport.NormalizeOptional(
            request.ExternalReference,
            200
        );
        var existing = await _refunds.GetByIdempotencyKeyAsync(idempotencyKey.Value, ct);
        if (existing is not null)
        {
            if (
                existing.RecordedPaymentId != payment.Id
                || existing.CustomerInvoiceId != invoice.Id
                || existing.Amount != request.Amount
                || !string.Equals(existing.Reason, reason, StringComparison.Ordinal)
                || !string.Equals(
                    existing.ExternalReference,
                    externalReference,
                    StringComparison.Ordinal
                )
            )
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["finance.refundIdempotencyConflict"]
                );

            return FinanceResponseMapper.ToRefund(existing, _ids, wasIdempotentReplay: true);
        }

        if (payment.Status == PaymentStatus.Voided || invoice.Status == InvoiceStatus.Voided)
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["finance.voidedRecordCannotRefund"]
            );
        if (
            !string.Equals(
                payment.CurrencyCode,
                invoice.CurrencyCode,
                StringComparison.OrdinalIgnoreCase
            )
            || payment.PayerPartyId != invoice.PayerPartyId
            || (
                payment.ReservationId.HasValue
                && invoice.ReservationId.HasValue
                && payment.ReservationId != invoice.ReservationId
            )
            || (
                payment.FacilityResourceProfileId.HasValue
                && invoice.FacilityResourceProfileId.HasValue
                && payment.FacilityResourceProfileId != invoice.FacilityResourceProfileId
            )
        )
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["finance.refundRelationshipMismatch"]
            );
        }

        var allocatedForPair = await _allocations.GetTotalByPaymentAndInvoiceAsync(
            payment.Id,
            invoice.Id,
            ct
        );
        var refundedForPair = await _refunds.GetTotalByPaymentAndInvoiceAsync(
            payment.Id,
            invoice.Id,
            ct
        );
        var refundableForPair = Math.Max(allocatedForPair - refundedForPair, 0m);
        if (
            request.Amount > refundableForPair
            || request.Amount > payment.AllocatedAmount
            || request.Amount > invoice.PaidAmount
        )
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["finance.refundExceedsCollectedAmount"]
            );

        var refund = new PaymentRefund
        {
            Id = Guid.NewGuid(),
            TenantId = tenant.Value,
            RecordedPaymentId = payment.Id,
            CustomerInvoiceId = invoice.Id,
            CurrencyCode = payment.CurrencyCode,
            Amount = request.Amount,
            IdempotencyKey = idempotencyKey.Value,
            Reason = reason,
            RefundedAtUtc = DateTime.UtcNow,
            RefundedByActorId = _currentUser.Id.Value,
            ExternalReference = externalReference,
        };

        payment.AllocatedAmount -= request.Amount;
        payment.Status =
            payment.AllocatedAmount == 0m
                ? PaymentStatus.Recorded
                : PaymentStatus.PartiallyAllocated;
        payment.Version++;
        invoice.PaidAmount -= request.Amount;
        invoice.RefreshSettlementStatus();
        invoice.Version++;

        await _refunds.AddAsync(refund, ct);
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            var replay = await _refunds.GetByIdempotencyKeyAsync(idempotencyKey.Value, ct);
            if (replay is not null)
            {
                if (
                    replay.RecordedPaymentId == payment.Id
                    && replay.CustomerInvoiceId == invoice.Id
                    && replay.Amount == request.Amount
                    && string.Equals(replay.Reason, reason, StringComparison.Ordinal)
                    && string.Equals(
                        replay.ExternalReference,
                        externalReference,
                        StringComparison.Ordinal
                    )
                )
                    return FinanceResponseMapper.ToRefund(replay, _ids, wasIdempotentReplay: true);

                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["finance.refundIdempotencyConflict"]
                );
            }

            return Error.Conflict(ErrorCodes.ConcurrencyConflict, _l["finance.refundStale"]);
        }
        catch (DbUpdateException exception)
            when (_unitOfWork.IsUniqueConstraintViolation(
                    exception,
                    FinanceUniqueConstraint.PaymentRefundIdempotencyKey
                )
            )
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            var replay = await _refunds.GetByIdempotencyKeyAsync(idempotencyKey.Value, ct);
            if (replay is null)
                throw;

            if (
                replay.RecordedPaymentId != payment.Id
                || replay.CustomerInvoiceId != invoice.Id
                || replay.Amount != request.Amount
                || !string.Equals(replay.Reason, reason, StringComparison.Ordinal)
                || !string.Equals(
                    replay.ExternalReference,
                    externalReference,
                    StringComparison.Ordinal
                )
            )
                return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.refundConflict"]);

            return FinanceResponseMapper.ToRefund(replay, _ids, wasIdempotentReplay: true);
        }
        catch (Exception)
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            throw;
        }

        _logger.LogInformation(
            "Finance payment refund recorded. RefundId={RefundId} PaymentId={PaymentId} InvoiceId={InvoiceId} TenantId={TenantId} Amount={Amount}",
            refund.Id,
            payment.Id,
            invoice.Id,
            tenant.Value,
            refund.Amount
        );

        return FinanceResponseMapper.ToRefund(refund, _ids);
    }
}

internal static class FinanceHandlerSupport
{
    // Finance amount columns use DECIMAL/NUMERIC(18,4) across all supported providers.
    // Reject values that would be rounded or overflowed by persistence so an idempotent
    // retry compares against the same semantic amount that was originally accepted.
    public static bool FitsFinanceDecimalStorage(decimal value) =>
        value > -100_000_000_000_000m
        && value < 100_000_000_000_000m
        && value == decimal.Round(value, 4);

    public static bool PaymentIntentMatches(
        RecordedPayment payment,
        Guid payerPartyId,
        Guid? reservationId,
        Guid? schedulableResourceId,
        Guid? facilityResourceProfileId,
        PaymentMethod method,
        string currencyCode,
        decimal amount,
        string? externalReference,
        string? reason
    ) =>
        payment.PayerPartyId == payerPartyId
        && payment.ReservationId == reservationId
        && payment.SchedulableResourceId == schedulableResourceId
        && payment.FacilityResourceProfileId == facilityResourceProfileId
        && payment.Method == method
        && string.Equals(payment.CurrencyCode, currencyCode, StringComparison.OrdinalIgnoreCase)
        && payment.Amount == amount
        && string.Equals(payment.ExternalReference, externalReference, StringComparison.Ordinal)
        && string.Equals(payment.Reason, reason, StringComparison.Ordinal);

    public static Result<Guid> RequireTenantAndPermission(
        ICurrentUser currentUser,
        string permission,
        ILocalizer l
    )
    {
        var tenantId = currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, l["finance.tenantRequired"]);
        if (!currentUser.HasPermission(permission))
            return Error.Forbidden(ErrorCodes.Forbidden, l["finance.permissionDenied"]);

        return tenantId.Value;
    }

    public static async Task<Result<Guid>> ResolvePartyAsync(
        Guid tenantId,
        string encryptedId,
        IIdEncryptionService ids,
        IPartyReader parties,
        ILocalizer l,
        CancellationToken ct
    )
    {
        var id = ResolveRequiredId(encryptedId, ids, l);
        if (!id.IsSuccess)
            return id.Error;

        var party = await parties.GetByIdAsync(tenantId, id.Value, ct);
        return party.IsSuccess
            ? party.Value.PartyId
            : Error.NotFound(ErrorCodes.NotFound, l["finance.partyNotFound"]);
    }

    public static Result<FinanceReferences> ResolveReferences(
        string? reservationId,
        string? priceSnapshotId,
        string? schedulableResourceId,
        string? facilityResourceProfileId,
        IIdEncryptionService ids,
        ILocalizer l
    )
    {
        var reservation = ResolveOptionalId(reservationId, ids, l);
        if (!reservation.IsSuccess)
            return reservation.Error;
        var snapshot = ResolveOptionalId(priceSnapshotId, ids, l);
        if (!snapshot.IsSuccess)
            return snapshot.Error;
        var resource = ResolveOptionalId(schedulableResourceId, ids, l);
        if (!resource.IsSuccess)
            return resource.Error;
        var profile = ResolveOptionalId(facilityResourceProfileId, ids, l);
        if (!profile.IsSuccess)
            return profile.Error;

        return new FinanceReferences(
            reservation.Value,
            snapshot.Value,
            resource.Value,
            profile.Value
        );
    }

    public static Result<Guid> ResolveRequiredId(
        string? encryptedId,
        IIdEncryptionService ids,
        ILocalizer l
    )
    {
        var id = ids.TryDecrypt(encryptedId ?? string.Empty);
        return id.HasValue && id.Value != Guid.Empty
            ? id.Value
            : Error.Validation(ErrorCodes.InvalidFormat, l["finance.invalidId"]);
    }

    private static Result<Guid?> ResolveOptionalId(
        string? encryptedId,
        IIdEncryptionService ids,
        ILocalizer l
    )
    {
        if (string.IsNullOrWhiteSpace(encryptedId))
            return (Guid?)null;

        var id = ids.TryDecrypt(encryptedId);
        return id.HasValue && id.Value != Guid.Empty
            ? id.Value
            : Error.Validation(ErrorCodes.InvalidFormat, l["finance.invalidId"]);
    }

    public static Result<string> NormalizeCurrency(string currencyCode, ILocalizer l)
    {
        var normalized = currencyCode?.Trim().ToUpperInvariant();
        return normalized is { Length: 3 } && normalized.All(char.IsLetter)
            ? normalized
            : Error.Validation(ErrorCodes.InvalidFormat, l["finance.currencyInvalid"]);
    }

    public static Result<string> NormalizeIdempotencyKey(string idempotencyKey, ILocalizer l)
    {
        var normalized = idempotencyKey?.Trim();
        return !string.IsNullOrWhiteSpace(normalized) && normalized.Length <= 120
            ? normalized
            : Error.Validation(ErrorCodes.Required, l["finance.idempotencyKeyInvalid"]);
    }

    public static Result<IReadOnlyList<CalculatedInvoiceLine>> CalculateLines(
        IReadOnlyList<FinanceInvoiceLineInput>? inputs,
        IIdEncryptionService ids,
        ILocalizer l
    )
    {
        if (inputs is null || inputs.Count == 0)
            return Error.Validation(ErrorCodes.Required, l["finance.invoiceLinesRequired"]);
        if (inputs.Count > 100)
            return Error.Validation(ErrorCodes.Range, l["finance.invoiceLinesLimit"]);

        var lines = new List<CalculatedInvoiceLine>(inputs.Count);
        foreach (var input in inputs)
        {
            var description = input.Description?.Trim();
            if (string.IsNullOrWhiteSpace(description))
                return Error.Validation(ErrorCodes.Required, l["finance.lineDescriptionRequired"]);
            if (
                description.Length > 500
                || input.Quantity <= 0m
                || input.UnitAmount < 0m
                || input.DiscountAmount < 0m
                || input.TaxAmount < 0m
                || !Enum.IsDefined(input.LineType)
                || !FitsFinanceDecimalStorage(input.Quantity)
                || !FitsFinanceDecimalStorage(input.UnitAmount)
                || !FitsFinanceDecimalStorage(input.DiscountAmount)
                || !FitsFinanceDecimalStorage(input.TaxAmount)
            )
            {
                return Error.Validation(ErrorCodes.Range, l["finance.invoiceLineInvalid"]);
            }

            var gross = input.Quantity * input.UnitAmount;
            var total = gross - input.DiscountAmount + input.TaxAmount;
            if (!FitsFinanceDecimalStorage(gross) || !FitsFinanceDecimalStorage(total))
                return Error.Validation(ErrorCodes.Range, l["finance.invoiceLineInvalid"]);
            if (input.DiscountAmount > gross)
                return Error.Validation(ErrorCodes.Range, l["finance.discountExceedsLine"]);

            var snapshotLineId = ResolveOptionalId(input.PriceSnapshotLineId, ids, l);
            if (!snapshotLineId.IsSuccess)
                return snapshotLineId.Error;

            lines.Add(
                new CalculatedInvoiceLine(
                    description,
                    input.LineType,
                    input.Quantity,
                    input.UnitAmount,
                    input.DiscountAmount,
                    input.TaxAmount,
                    total,
                    snapshotLineId.Value
                )
            );
        }

        return lines;
    }

    public static FinanceTotals CalculateTotals(IReadOnlyList<CalculatedInvoiceLine> lines) =>
        new(
            lines.Sum(line => line.Quantity * line.UnitAmount),
            lines.Sum(line => line.DiscountAmount),
            lines.Sum(line => line.TaxAmount),
            lines.Sum(line => line.TotalAmount)
        );

    public static async Task<string> GenerateInvoiceNumberAsync(
        ICustomerInvoiceRepository invoices,
        CancellationToken ct
    ) => await GenerateNumberAsync("INV", invoices.InvoiceNumberExistsAsync, ct);

    public static async Task<string> GeneratePaymentNumberAsync(
        IRecordedPaymentRepository payments,
        CancellationToken ct
    ) => await GenerateNumberAsync("PAY", payments.PaymentNumberExistsAsync, ct);

    public static async Task<string> GenerateReceiptNumberAsync(
        IPaymentReceiptRepository receipts,
        CancellationToken ct
    ) => await GenerateNumberAsync("RCT", receipts.ReceiptNumberExistsAsync, ct);

    public static bool Exceeds(string? value, int maximum) =>
        value is not null && value.Trim().Length > maximum;

    public static string? NormalizeOptional(string? value, int maximum)
    {
        var normalized = value?.Trim();
        return string.IsNullOrWhiteSpace(normalized)
            ? null
            : normalized[..Math.Min(normalized.Length, maximum)];
    }

    private static async Task<string> GenerateNumberAsync(
        string prefix,
        Func<string, CancellationToken, Task<bool>> exists,
        CancellationToken ct
    )
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var candidate = $"{prefix}-{DateTime.UtcNow:yyyyMMdd}-{RandomSuffix(6)}";
            if (!await exists(candidate, ct))
                return candidate;
        }

        return $"{prefix}-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..26];
    }

    private static string RandomSuffix(int length)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        Span<char> buffer = stackalloc char[length];
        for (var index = 0; index < length; index++)
            buffer[index] = alphabet[Random.Shared.Next(alphabet.Length)];

        return new string(buffer);
    }

    internal sealed record FinanceReferences(
        Guid? ReservationId,
        Guid? PriceSnapshotId,
        Guid? SchedulableResourceId,
        Guid? FacilityResourceProfileId
    );

    internal sealed record CalculatedInvoiceLine(
        string Description,
        InvoiceLineType LineType,
        decimal Quantity,
        decimal UnitAmount,
        decimal DiscountAmount,
        decimal TaxAmount,
        decimal TotalAmount,
        Guid? PriceSnapshotLineId
    );

    internal sealed record FinanceTotals(
        decimal Subtotal,
        decimal Discount,
        decimal Tax,
        decimal Total
    );
}

internal static class FinanceResponseMapper
{
    public static RecordedPaymentResponse ToPayment(
        RecordedPayment payment,
        IIdEncryptionService ids,
        bool wasIdempotentReplay = false
    ) =>
        new(
            ids.Encrypt(payment.Id),
            payment.PaymentNumber,
            payment.Status,
            payment.Method,
            payment.CurrencyCode,
            payment.Amount,
            payment.AllocatedAmount,
            payment.UnallocatedAmount,
            ids.Encrypt(payment.PayerPartyId),
            EncryptOptional(payment.ReservationId, ids),
            EncryptOptional(payment.SchedulableResourceId, ids),
            EncryptOptional(payment.FacilityResourceProfileId, ids),
            payment.RecordedAtUtc,
            payment.ExternalReference,
            payment.Reason,
            wasIdempotentReplay
        );

    public static PaymentAllocationResponse ToAllocation(
        PaymentAllocation allocation,
        IIdEncryptionService ids,
        bool wasIdempotentReplay = false
    ) =>
        new(
            ids.Encrypt(allocation.Id),
            ids.Encrypt(allocation.PaymentId),
            ids.Encrypt(allocation.InvoiceId),
            allocation.Amount,
            allocation.AllocatedAtUtc,
            wasIdempotentReplay
        );

    public static PaymentReceiptResponse ToReceipt(
        PaymentReceipt receipt,
        IIdEncryptionService ids,
        bool wasIdempotentReplay = false
    ) =>
        new(
            ids.Encrypt(receipt.Id),
            ids.Encrypt(receipt.RecordedPaymentId),
            receipt.ReceiptNumber,
            receipt.IssuedAtUtc,
            wasIdempotentReplay
        );

    public static PaymentRefundResponse ToRefund(
        PaymentRefund refund,
        IIdEncryptionService ids,
        bool wasIdempotentReplay = false
    ) =>
        new(
            ids.Encrypt(refund.Id),
            ids.Encrypt(refund.RecordedPaymentId),
            ids.Encrypt(refund.CustomerInvoiceId),
            refund.CurrencyCode,
            refund.Amount,
            refund.Reason,
            refund.RefundedAtUtc,
            wasIdempotentReplay
        );

    public static string? EncryptOptional(Guid? id, IIdEncryptionService ids) =>
        id.HasValue ? ids.Encrypt(id.Value) : null;
}
