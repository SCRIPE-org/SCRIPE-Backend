using Core.Application.Common;
using Core.Application.Localization;
using Finance.Application.Abstractions;
using Finance.Application.DTOs;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Finance.Application.Commands;

public sealed partial class RecordExternalPaymentCommandHandler
{
    private async Task<Result<RecordedPaymentResponse>> CommitPaymentAsync(
        Guid tenantId,
        Guid payerId,
        FinanceHandlerSupport.FinanceReferences refs,
        FinanceHandlerSupport.ResolvedScopeMetadata scope,
        RecordExternalPaymentCommand request,
        string currency,
        string idempotencyKey,
        string? externalReference,
        string? reason,
        CancellationToken ct
    )
    {
        var payment = new RecordedPayment
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PaymentNumber = await FinanceHandlerSupport.GeneratePaymentNumberAsync(_payments, ct),
            Status = PaymentStatus.Recorded,
            Method = request.Method,
            CurrencyCode = currency,
            Amount = request.Amount,
            AllocatedAmount = 0m,
            PayerPartyId = payerId,
            ReservationId = refs.ReservationId,
            SchedulableResourceId = refs.SchedulableResourceId,
            FacilityResourceProfileId = refs.FacilityResourceProfileId,
            ScopeLevel = scope.ScopeLevel,
            BranchId = scope.BranchId,
            SiteId = scope.SiteId,
            DepartmentId = scope.DepartmentId,
            SourceEntityTypeKey = scope.SourceEntityTypeKey,
            SourceEntityId = scope.SourceEntityId,
            RecordedAtUtc = DateTime.UtcNow,
            RecordedByActorId = _currentUser.Id!.Value,
            IdempotencyKey = idempotencyKey,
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
            var replay = await _payments.GetByIdempotencyKeyAsync(idempotencyKey, ct);
            if (replay is null)
                throw;
            return FinanceHandlerSupport.PaymentIntentMatches(
                replay,
                payerId,
                refs.ReservationId,
                refs.SchedulableResourceId,
                refs.FacilityResourceProfileId,
                request.Method,
                currency,
                request.Amount,
                externalReference,
                reason,
                scope
            )
                ? FinanceResponseMapper.ToPayment(replay, _ids, wasIdempotentReplay: true)
                : Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["finance.paymentIdempotencyConflict"]
                );
        }
        catch (Exception)
        {
            _unitOfWork.DiscardTrackedChangesAfterFailedSave();
            throw;
        }

        _logger.LogInformation(
            "Finance payment recorded. PaymentId={PaymentId} TenantId={TenantId} PayerPartyId={PayerPartyId} Currency={Currency} Amount={Amount}",
            payment.Id,
            tenantId,
            payment.PayerPartyId,
            payment.CurrencyCode,
            payment.Amount
        );
        return FinanceResponseMapper.ToPayment(payment, _ids);
    }
}
