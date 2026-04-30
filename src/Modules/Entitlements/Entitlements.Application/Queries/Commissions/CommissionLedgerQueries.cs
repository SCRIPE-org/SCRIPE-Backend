using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using MediatR;

namespace Entitlements.Application.Queries;

public record GetCommissionLedgersQuery(
    string? TenantId,
    int Page,
    int PageSize,
    string? Status,
    PaymentGatewayType? Gateway,
    DateTime? FromDate,
    DateTime? ToDate) : IQuery<PagedResult<CommissionLedgerResponse>>;

public class GetCommissionLedgersQueryHandler : IQueryHandler<GetCommissionLedgersQuery, PagedResult<CommissionLedgerResponse>>
{
    private readonly ICommissionLedgerRepository _repository;

    public GetCommissionLedgersQueryHandler(ICommissionLedgerRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<PagedResult<CommissionLedgerResponse>>> Handle(GetCommissionLedgersQuery request, CancellationToken ct)
    {
        Guid? tenantId = Guid.TryParse(request.TenantId, out var parsedId) ? parsedId : null;
        CommissionLedgerStatus? status = Enum.TryParse<CommissionLedgerStatus>(request.Status, true, out var parsedStatus) ? parsedStatus : null;

        var (items, totalCount) = await _repository.GetPagedAsync(
            tenantId,
            status,
            request.Gateway,
            request.FromDate,
            request.ToDate,
            request.Page,
            request.PageSize,
            ct);

        var dtos = items.Select(x => new CommissionLedgerResponse(
            x.Id,
            x.TenantId,
            x.UserSubscriptionId,
            x.PaymentTransactionId,
            x.CommissionInvoiceId,
            x.Gateway,
            x.GatewayTransactionId,
            x.GrossAmount,
            x.CommissionRate,
            x.CommissionAmount,
            x.Currency.ToString(),
            x.Status.ToString(),
            x.Notes,
            x.CreatedAt,
            x.ModifiedAt
        )).ToList();

        return Result.Success(new PagedResult<CommissionLedgerResponse>(dtos, totalCount, request.Page, request.PageSize));
    }
}
