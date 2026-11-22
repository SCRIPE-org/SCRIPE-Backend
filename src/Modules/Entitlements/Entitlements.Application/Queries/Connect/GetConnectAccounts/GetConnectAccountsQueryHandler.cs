using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Queries.Connect;
using Entitlements.Application.Queries.Connect.GetConnectAccounts;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Connect.GetConnectAccounts;

/// <summary>
/// Returns paginated list of all Connect accounts (platform admin view).
/// </summary>
public sealed class GetConnectAccountsQueryHandler
    : IRequestHandler<GetConnectAccountsQuery, Result<PagedResult<ConnectAccountListResponse>>>
{
    private readonly ITenantStripeAccountRepository _accountRepo;
    private readonly IConnectPlatformSettingsRepository _settingsRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ITenantInfoResolver _tenantInfoResolver;

    public GetConnectAccountsQueryHandler(
        ITenantStripeAccountRepository accountRepo,
        IConnectPlatformSettingsRepository settingsRepo,
        IIdEncryptionService idEncryption,
        ITenantInfoResolver tenantInfoResolver
    )
    {
        _accountRepo = accountRepo;
        _settingsRepo = settingsRepo;
        _idEncryption = idEncryption;
        _tenantInfoResolver = tenantInfoResolver;
    }

    public async Task<Result<PagedResult<ConnectAccountListResponse>>> Handle(
        GetConnectAccountsQuery request,
        CancellationToken ct
    )
    {
        var pageSize = Math.Min(request.PageSize, 100);

        ConnectOnboardingStatus? statusFilter = null;
        if (
            !string.IsNullOrEmpty(request.Status)
            && Enum.TryParse<ConnectOnboardingStatus>(request.Status, true, out var parsed)
        )
        {
            statusFilter = parsed;
        }

        var (items, totalCount) = await _accountRepo.GetPagedAsync(
            request.Page,
            pageSize,
            request.Search,
            statusFilter,
            ct
        );

        // Commission rate from DB singleton — single source of truth
        var platformSettings = await _settingsRepo.GetAsync(ct);
        var defaultRate = platformSettings?.GlobalCommissionRate ?? 0.10m;

        var tenantIds = items.Select(x => x.TenantId).Distinct().ToList();
        var tenantDict = await _tenantInfoResolver.GetByIdsAsync(tenantIds, ct);

        var responses = items
            .Where(a => !tenantDict.TryGetValue(a.TenantId, out var info) || !info.IsInternal)
            .Select(a =>
            {
                tenantDict.TryGetValue(a.TenantId, out var tenantInfo);
                var tenantName = tenantInfo?.Name ?? "Unknown Tenant";

                return new ConnectAccountListResponse(
                    Id: _idEncryption.Encrypt(a.Id),
                    TenantId: _idEncryption.Encrypt(a.TenantId),
                    TenantName: tenantName,
                    StripeAccountId: a.StripeAccountId,
                    OnboardingStatus: a.OnboardingStatus.ToString(),
                    ChargesEnabled: a.ChargesEnabled,
                    PayoutsEnabled: a.PayoutsEnabled,
                    Country: a.Country,
                    EffectiveCommissionRate: a.CommissionRate ?? defaultRate,
                    TotalPayoutsAmount: a.TotalPayoutsAmount,
                    CreatedAt: a.CreatedAt
                );
            })
            .ToList();

        return new PagedResult<ConnectAccountListResponse>(
            responses,
            totalCount,
            request.Page,
            pageSize
        );
    }
}
