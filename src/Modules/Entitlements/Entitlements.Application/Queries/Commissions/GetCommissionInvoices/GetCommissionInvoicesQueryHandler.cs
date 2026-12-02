using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Commissions.GetCommissionInvoices;
using Entitlements.Application.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Commissions.GetCommissionInvoices;

/// <summary>
/// Executes read operations to resolve the <see cref="GetCommissionInvoices"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetCommissionInvoicesQueryHandler
    : IRequestHandler<GetCommissionInvoicesQuery, Result<PagedResult<CommissionInvoiceResponse>>>
{
    private readonly ICommissionInvoiceRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPermissionChecker? _permissionChecker;
    private readonly ICurrentUser? _currentUser;

    public GetCommissionInvoicesQueryHandler(
        ICommissionInvoiceRepository repository,
        IIdEncryptionService idEncryption,
        IPermissionChecker? permissionChecker = null,
        ICurrentUser? currentUser = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _permissionChecker = permissionChecker;
        _currentUser = currentUser;
    }

    public async Task<Result<PagedResult<CommissionInvoiceResponse>>> Handle(
        GetCommissionInvoicesQuery request,
        CancellationToken ct
    )
    {
        var scopedTenant = await EntitlementsTenantAccessGuard.ResolveScopedTenantIdAsync(
            request.TenantId,
            _idEncryption,
            _permissionChecker,
            _currentUser,
            forceCallerTenantWhenOmitted: true,
            ct
        );
        if (scopedTenant.IsFailure)
            return scopedTenant.Error;

        var tenantId = scopedTenant.Value;
        CommissionInvoiceStatus? status = Enum.TryParse<CommissionInvoiceStatus>(
            request.Status,
            true,
            out var parsedStatus
        )
            ? parsedStatus
            : null;

        var (items, totalCount) = await _repository.GetPagedAsync(
            tenantId,
            status,
            request.FromDate,
            request.ToDate,
            request.Page,
            request.PageSize,
            ct
        );

        var dtos = items
            .Select(x => new CommissionInvoiceResponse(
                _idEncryption.Encrypt(x.Id),
                _idEncryption.Encrypt(x.TenantId),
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
            ))
            .ToList();

        return Result.Success(
            new PagedResult<CommissionInvoiceResponse>(
                dtos,
                totalCount,
                request.Page,
                request.PageSize
            )
        );
    }
}
