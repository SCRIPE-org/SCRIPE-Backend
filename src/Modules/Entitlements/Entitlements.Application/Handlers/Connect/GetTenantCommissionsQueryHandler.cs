using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Entitlements.Application.Queries;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Handlers.Connect;

/// <summary>
/// Returns paginated commissions for a specific tenant.
/// </summary>
public sealed class GetTenantCommissionsQueryHandler
    : IQueryHandler<GetTenantCommissionsQuery, PagedResult<CommissionResponse>>
{
    private readonly IPlatformCommissionRepository _commissionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _localizer;

    public GetTenantCommissionsQueryHandler(
        IPlatformCommissionRepository commissionRepo,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _commissionRepo = commissionRepo;
        _idEncryption = idEncryption;
        _localizer = localizer;
    }

    public async Task<Result<PagedResult<CommissionResponse>>> Handle(
        GetTenantCommissionsQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.Validation(_localizer["stripeConnect.invalidTenantId"]);

        var pageSize = Math.Min(request.PageSize, 100);

        CommissionStatus? statusFilter = null;
        if (!string.IsNullOrEmpty(request.Status) &&
            Enum.TryParse<CommissionStatus>(request.Status, true, out var parsed))
        {
            statusFilter = parsed;
        }

        var (items, totalCount) = await _commissionRepo.GetByTenantIdPagedAsync(
            tenantId, request.Page, pageSize, statusFilter,
            request.FromDate, request.ToDate, ct
        );

        var responses = items.Select(MapToResponse).ToList();
        return new PagedResult<CommissionResponse>(responses, totalCount, request.Page, pageSize);
    }

    private CommissionResponse MapToResponse(PlatformCommission c) => new(
        Id: _idEncryption.Encrypt(c.Id),
        TenantId: _idEncryption.Encrypt(c.TenantId),
        UserSubscriptionId: _idEncryption.Encrypt(c.UserSubscriptionId),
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
    );
}

/// <summary>
/// Returns paginated commissions across all tenants (platform admin).
/// </summary>
public sealed class GetAllCommissionsQueryHandler
    : IQueryHandler<GetAllCommissionsQuery, PagedResult<CommissionResponse>>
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
        if (!string.IsNullOrEmpty(request.Status) &&
            Enum.TryParse<CommissionStatus>(request.Status, true, out var parsed))
        {
            statusFilter = parsed;
        }

        var (items, totalCount) = await _commissionRepo.GetAllPagedAsync(
            request.Page, pageSize, statusFilter,
            request.FromDate, request.ToDate, ct
        );

        var responses = items.Select(c => new CommissionResponse(
            Id: _idEncryption.Encrypt(c.Id),
            TenantId: _idEncryption.Encrypt(c.TenantId),
            UserSubscriptionId: _idEncryption.Encrypt(c.UserSubscriptionId),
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
        )).ToList();

        return new PagedResult<CommissionResponse>(responses, totalCount, request.Page, pageSize);
    }
}
