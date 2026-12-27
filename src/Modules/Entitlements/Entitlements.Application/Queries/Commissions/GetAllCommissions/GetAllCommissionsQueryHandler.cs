using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Entitlements.Application.Queries.Commissions.GetAllCommissions;
using Entitlements.Application.Queries.Connect;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Commissions.GetAllCommissions;

/// <summary>
/// Returns paginated commissions across all tenants (platform user).
/// </summary>
public sealed class GetAllCommissionsQueryHandler
    : IRequestHandler<GetAllCommissionsQuery, Result<PagedResult<CommissionResponse>>>
{
    private readonly IPlatformCommissionRepository _commissionRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetAllCommissionsQueryHandler(
        IPlatformCommissionRepository commissionRepo,
        IIdEncryptionService idEncryption
    )
    {
        _commissionRepo = commissionRepo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<CommissionResponse>>> Handle(
        GetAllCommissionsQuery request,
        CancellationToken ct
    )
    {
        var pageSize = Math.Min(request.PageSize, 100);

        CommissionStatus? statusFilter = null;
        if (
            !string.IsNullOrEmpty(request.Status)
            && Enum.TryParse<CommissionStatus>(request.Status, true, out var parsed)
        )
        {
            statusFilter = parsed;
        }

        var (items, totalCount) = await _commissionRepo.GetAllPagedAsync(
            request.Page,
            pageSize,
            statusFilter,
            request.FromDate,
            request.ToDate,
            ct
        );

        var responses = items
            .Select(c => new CommissionResponse(
                Id: _idEncryption.Encrypt(c.Id),
                TenantId: _idEncryption.Encrypt(c.TenantId),
                CustomerAccountSubscriptionId: c.CustomerAccountSubscriptionId.HasValue
                    ? _idEncryption.Encrypt(c.CustomerAccountSubscriptionId.Value)
                    : null,
                StripePaymentIntentId: c.StripePaymentIntentId,
                GrossAmount: c.GrossAmount,
                CommissionAmount: c.CommissionAmount,
                CommissionRate: c.CommissionRate,
                NetAmount: c.NetAmount,
                Currency: c.Currency,
                Status: c.Status.ToString(),
                CollectedAt: c.CollectedAt,
                RefundedAt: c.RefundedAt,
                RefundedAmount: c.RefundedAmount,
                CreatedAt: c.CreatedAt
            ))
            .ToList();

        return new PagedResult<CommissionResponse>(responses, totalCount, request.Page, pageSize);
    }
}
