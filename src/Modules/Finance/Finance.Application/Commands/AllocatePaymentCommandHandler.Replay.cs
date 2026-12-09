using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Application.DTOs;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Finance.Application.Commands;

public sealed partial class AllocatePaymentCommandHandler
{
    private async Task<Result<PaymentAllocationResponse>> CommitAllocationAsync(
        Guid tenantId,
        RecordedPayment payment,
        CustomerInvoice invoice,
        decimal amount,
        string idempotencyKey,
        IReadOnlyList<FinanceLineSettlementHelper.LineAllocationPlan> plans,
        IReadOnlyList<FinanceHandlerSupport.DecodedLineAttribution>? explicitLines,
        CancellationToken ct
    )
    {
        var allocation = new PaymentAllocation
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PaymentId = payment.Id,
            InvoiceId = invoice.Id,
            Amount = amount,
            AllocatedAtUtc = DateTime.UtcNow,
            IdempotencyKey = idempotencyKey,
        };

        payment.AllocatedAmount += amount;
        payment.Status =
            payment.UnallocatedAmount == 0m
                ? PaymentStatus.Allocated
                : PaymentStatus.PartiallyAllocated;
        payment.Version++;
        invoice.PaidAmount += amount;
        invoice.RefreshSettlementStatus();
        invoice.Version++;

        await _allocations.AddAsync(allocation, ct);
        var createdLineDtos = await ApplyLineAllocationsAsync(tenantId, allocation.Id, plans, ct);

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            var replay = await _allocations.GetByIdempotencyKeyAsync(idempotencyKey, ct);
            if (replay is not null)
                return await BuildReplayOrConflictAsync(
                    replay,
                    payment.Id,
                    invoice.Id,
                    amount,
                    explicitLines,
                    ct
                );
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
            var replay = await _allocations.GetByIdempotencyKeyAsync(idempotencyKey, ct);
            if (replay is not null)
                return await BuildReplayOrConflictAsync(
                    replay,
                    payment.Id,
                    invoice.Id,
                    amount,
                    explicitLines,
                    ct
                );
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
            tenantId,
            payment.Id,
            invoice.Id,
            allocation.Amount
        );

        return FinanceResponseMapper.ToAllocation(
            allocation,
            _ids,
            lineAllocations: createdLineDtos.Count > 0 ? createdLineDtos : null
        );
    }

    private async Task<List<PaymentLineAttributionResponse>> ApplyLineAllocationsAsync(
        Guid tenantId,
        Guid allocationId,
        IReadOnlyList<FinanceLineSettlementHelper.LineAllocationPlan> plans,
        CancellationToken ct
    )
    {
        var createdLineDtos = new List<PaymentLineAttributionResponse>(plans.Count);
        foreach (var plan in plans)
        {
            plan.Line.AllocatedAmount += plan.Amount;
            _invoiceLines?.Update(plan.Line);

            if (_allocationLines is not null)
            {
                await _allocationLines.AddAsync(
                    new PaymentAllocationLine
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        PaymentAllocationId = allocationId,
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

    private async Task<Result<PaymentAllocationResponse>> BuildReplayOrConflictAsync(
        PaymentAllocation existing,
        Guid paymentId,
        Guid invoiceId,
        decimal amount,
        IReadOnlyList<FinanceHandlerSupport.DecodedLineAttribution>? explicitLines,
        CancellationToken ct
    )
    {
        if (
            existing.PaymentId != paymentId
            || existing.InvoiceId != invoiceId
            || existing.Amount != amount
        )
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.allocationConflict"]);

        IReadOnlyList<PaymentAllocationLine> persisted = _allocationLines is not null
            ? await _allocationLines.GetByAllocationIdAsync(existing.Id, ct)
            : [];
        if (
            explicitLines is { Count: > 0 }
            && _allocationLines is not null
            && !FinanceLineSettlementHelper.ExplicitLinesMatchPersisted(
                explicitLines,
                persisted.Select(x => (x.CustomerInvoiceLineId, x.Amount)).ToArray()
            )
        )
        {
            return Error.Conflict(ErrorCodes.OperationConflict, _l["finance.allocationConflict"]);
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

        return FinanceResponseMapper.ToAllocation(
            existing,
            _ids,
            wasIdempotentReplay: true,
            lineAllocations: lineDtos
        );
    }
}
