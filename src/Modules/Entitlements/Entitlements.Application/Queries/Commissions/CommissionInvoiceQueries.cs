using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using AstraFlow.Mediator;
using Core.Application.Cqrs;

namespace Entitlements.Application.Queries;

public record GetCommissionInvoicesQuery(
    string? TenantId,
    int Page,
    int PageSize,
    string? Status,
    DateTime? FromDate,
    DateTime? ToDate) : IQuery<PagedResult<CommissionInvoiceResponse>>;

public class GetCommissionInvoicesQueryHandler : IQueryHandler<GetCommissionInvoicesQuery, PagedResult<CommissionInvoiceResponse>>
{
    private readonly ICommissionInvoiceRepository _repository;

    public GetCommissionInvoicesQueryHandler(ICommissionInvoiceRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<PagedResult<CommissionInvoiceResponse>>> Handle(GetCommissionInvoicesQuery request, CancellationToken ct)
    {
        Guid? tenantId = Guid.TryParse(request.TenantId, out var parsedId) ? parsedId : null;
        CommissionInvoiceStatus? status = Enum.TryParse<CommissionInvoiceStatus>(request.Status, true, out var parsedStatus) ? parsedStatus : null;

        var (items, totalCount) = await _repository.GetPagedAsync(
            tenantId,
            status,
            request.FromDate,
            request.ToDate,
            request.Page,
            request.PageSize,
            ct);

        var dtos = items.Select(x => new CommissionInvoiceResponse(
            x.Id,
            x.TenantId,
            x.InvoiceNumber,
            x.PeriodStart,
            x.PeriodEnd,
            x.TotalCommission,
            x.Currency.ToString(),
            x.Status.ToString(),
            x.DueDate,
            x.PaidAt,
            x.ChargeGateway,
            x.ChargeGatewayTxId,
            x.AutoChargeAttempts,
            x.LastChargeAttemptAt,
            x.LastChargeFailureReason,
            x.NextRetryAt,
            x.Trigger.ToString(),
            x.Notes,
            x.CreatedAt,
            x.ModifiedAt
        )).ToList();

        return Result.Success(new PagedResult<CommissionInvoiceResponse>(dtos, totalCount, request.Page, request.PageSize));
    }
}
