using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Queries;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Handlers.Connect;

/// <summary>
/// Returns paginated list of all Connect accounts (platform admin view).
/// </summary>
public sealed class GetConnectAccountsQueryHandler
    : IQueryHandler<GetConnectAccountsQuery, PagedResult<ConnectAccountListResponse>>
{
    private readonly ITenantStripeAccountRepository _accountRepo;
    private readonly IStripeConnectService _connectService;
    private readonly IIdEncryptionService _idEncryption;

    public GetConnectAccountsQueryHandler(
        ITenantStripeAccountRepository accountRepo,
        IStripeConnectService connectService,
        IIdEncryptionService idEncryption
    )
    {
        _accountRepo = accountRepo;
        _connectService = connectService;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<ConnectAccountListResponse>>> Handle(
        GetConnectAccountsQuery request,
        CancellationToken ct
    )
    {
        var pageSize = Math.Min(request.PageSize, 100);

        ConnectOnboardingStatus? statusFilter = null;
        if (!string.IsNullOrEmpty(request.Status) &&
            Enum.TryParse<ConnectOnboardingStatus>(request.Status, true, out var parsed))
        {
            statusFilter = parsed;
        }

        var (items, totalCount) = await _accountRepo.GetPagedAsync(
            request.Page, pageSize, request.Search, statusFilter, ct
        );

        var defaultRate = _connectService.GetDefaultCommissionRate();

        var responses = items.Select(a => new ConnectAccountListResponse(
            Id: _idEncryption.Encrypt(a.Id),
            TenantId: _idEncryption.Encrypt(a.TenantId),
            StripeAccountId: a.StripeAccountId,
            OnboardingStatus: a.OnboardingStatus.ToString(),
            ChargesEnabled: a.ChargesEnabled,
            PayoutsEnabled: a.PayoutsEnabled,
            Country: a.Country,
            EffectiveCommissionRate: a.CommissionRate ?? defaultRate,
            TotalPayoutsAmount: a.TotalPayoutsAmount,
            CreatedAt: a.CreatedAt
        )).ToList();

        return new PagedResult<ConnectAccountListResponse>(responses, totalCount, request.Page, pageSize);
    }
}
