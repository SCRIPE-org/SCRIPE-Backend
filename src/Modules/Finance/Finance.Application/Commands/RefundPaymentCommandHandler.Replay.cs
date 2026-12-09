using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Application.DTOs;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Finance.Application.Commands;

public sealed partial class RefundPaymentCommandHandler
{
    private async Task<Result<PaymentRefundResponse>> CommitRefundAsync(
        Guid tenantId,
        RecordedPayment payment,
        CustomerInvoice invoice,
        decimal amount,
        string idempotencyKey,
        string reason,
        string? externalReference,
        IReadOnlyList<FinanceLineSettlementHelper.LineRefundPlan> plans,
        IReadOnlyList<FinanceHandlerSupport.DecodedLineAttribution>? explicitLines,
        CancellationToken ct
    )
    {
        var refund = new PaymentRefund
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            RecordedPaymentId = payment.Id,
            CustomerInvoiceId = invoice.Id,
            CurrencyCode = payment.CurrencyCode,
            Amount = amount,
            IdempotencyKey = idempotencyKey,
            Reason = reason,
            RefundedAtUtc = DateTime.UtcNow,
            RefundedByActorId = _currentUser.Id!.Value,
            ExternalReference = externalReference,
        };

        payment.AllocatedAmount -= amount;
        payment.Status =
            payment.AllocatedAmount == 0m
                ? PaymentStatus.Recorded
                : PaymentStatus.PartiallyAllocated;
        payment.Version++;
        invoice.PaidAmount -= amount;
        invoice.RefreshSettlementStatus();
        invoice.Version++;

        await _refunds.AddAsync(refund, ct);
        var createdLineDtos = await ApplyLineRefundsAsync(tenantId, refund.Id, plans, ct);

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            var replay = await _refunds.GetByIdempotencyKeyAsync(idempotencyKey, ct);
            if (replay is not null)
                return await BuildReplayOrConflictAsync(
                    replay,
                    payment.Id,
                    invoice.Id,
                    amount,
                    reason,
                    externalReference,
                    explicitLines,
                    "finance.refundIdempotencyConflict",
                    ct
                );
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
            var replay = await _refunds.GetByIdempotencyKeyAsync(idempotencyKey, ct);
            if (replay is not null)
                return await BuildReplayOrConflictAsync(
                    replay,
                    payment.Id,
                    invoice.Id,
                    amount,
                    reason,
                    externalReference,
                    explicitLines,
                    "finance.refundConflict",
                    ct
                );
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.refundConflict"]);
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
            tenantId,
            refund.Amount
        );

        return FinanceResponseMapper.ToRefund(
            refund,
            _ids,
            lineRefunds: createdLineDtos.Count > 0 ? createdLineDtos : null
        );
    }

    private async Task<List<PaymentLineAttributionResponse>> ApplyLineRefundsAsync(
        Guid tenantId,
        Guid refundId,
        IReadOnlyList<FinanceLineSettlementHelper.LineRefundPlan> plans,
        CancellationToken ct
    )
    {
        var createdLineDtos = new List<PaymentLineAttributionResponse>(plans.Count);
        foreach (var plan in plans)
        {
            plan.Line.RefundedAmount += plan.Amount;
            _invoiceLines?.Update(plan.Line);

            if (_refundLines is not null)
            {
                await _refundLines.AddAsync(
                    new PaymentRefundLine
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        PaymentRefundId = refundId,
                        CustomerInvoiceLineId = plan.Line.Id,
                        Amount = plan.Amount,
                        ScopeLevel = plan.Line.ScopeLevel,
                        BranchId = plan.EffectiveScope.BranchId,
                        SiteId = plan.EffectiveScope.SiteId,
                        DepartmentId = plan.EffectiveScope.DepartmentId,
                        FacilityResourceProfileId = plan.EffectiveScope.FacilityResourceProfileId,
                    },
                    ct
                );
            }

            createdLineDtos.Add(
                new PaymentLineAttributionResponse(
                    _ids.Encrypt(plan.Line.Id),
                    plan.Amount,
                    FinanceResponseMapper.EncryptOptional(plan.EffectiveScope.BranchId, _ids),
                    FinanceResponseMapper.EncryptOptional(
                        plan.EffectiveScope.FacilityResourceProfileId,
                        _ids
                    )
                )
            );
        }

        return createdLineDtos;
    }

    private async Task<Result<PaymentRefundResponse>> BuildReplayOrConflictAsync(
        PaymentRefund existing,
        Guid paymentId,
        Guid invoiceId,
        decimal amount,
        string reason,
        string? externalReference,
        IReadOnlyList<FinanceHandlerSupport.DecodedLineAttribution>? explicitLines,
        string conflictLocalizationKey,
        CancellationToken ct
    )
    {
        if (
            existing.RecordedPaymentId != paymentId
            || existing.CustomerInvoiceId != invoiceId
            || existing.Amount != amount
            || !string.Equals(existing.Reason, reason, StringComparison.Ordinal)
            || !string.Equals(
                existing.ExternalReference,
                externalReference,
                StringComparison.Ordinal
            )
        )
        {
            return Error.Conflict(ErrorCodes.OperationConflict, _l[conflictLocalizationKey]);
        }

        IReadOnlyList<PaymentRefundLine> persisted = _refundLines is not null
            ? await _refundLines.GetByRefundIdAsync(existing.Id, ct)
            : [];
        if (
            explicitLines is { Count: > 0 }
            && _refundLines is not null
            && !FinanceLineSettlementHelper.ExplicitLinesMatchPersisted(
                explicitLines,
                persisted.Select(x => (x.CustomerInvoiceLineId, x.Amount)).ToArray()
            )
        )
        {
            return Error.Conflict(ErrorCodes.OperationConflict, _l[conflictLocalizationKey]);
        }

        IReadOnlyList<PaymentLineAttributionResponse>? lineDtos =
            persisted.Count > 0
                ? persisted
                    .Select(l => new PaymentLineAttributionResponse(
                        _ids.Encrypt(l.CustomerInvoiceLineId),
                        l.Amount,
                        FinanceResponseMapper.EncryptOptional(l.BranchId, _ids),
                        FinanceResponseMapper.EncryptOptional(l.FacilityResourceProfileId, _ids)
                    ))
                    .ToArray()
                : null;

        return FinanceResponseMapper.ToRefund(
            existing,
            _ids,
            wasIdempotentReplay: true,
            lineRefunds: lineDtos
        );
    }
}
