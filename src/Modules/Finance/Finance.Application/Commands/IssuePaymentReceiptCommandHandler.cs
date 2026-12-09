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
        if (payment is null || payment.IsDeleted || payment.TenantId != tenant.Value)
            return Error.NotFound(ErrorCodes.NotFound, _l["finance.recordNotFound"]);

        var scopeResult = await _scope.EnsureCanAccessPaymentAsync(tenant.Value, payment, ct);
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
