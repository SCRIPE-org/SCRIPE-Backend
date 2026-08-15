using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;

namespace Marketplace.Application.Queries;

/// <summary>Returns the current platform-wide marketplace commission settings.</summary>
public sealed record GetMarketplaceCommissionSettingsQuery : IQuery<MarketplaceCommissionSettingsResponse>;

public sealed record MarketplaceCommissionSettingsResponse(decimal GlobalCommissionRate);

public sealed class GetMarketplaceCommissionSettingsQueryHandler(
    IMarketplaceCommissionSettingsRepository settingsRepo
) : IRequestHandler<GetMarketplaceCommissionSettingsQuery, MarketplaceCommissionSettingsResponse>
{
    public async Task<MarketplaceCommissionSettingsResponse> Handle(
        GetMarketplaceCommissionSettingsQuery request, CancellationToken ct)
    {
        var settings = await settingsRepo.GetAsync(ct);
        return new MarketplaceCommissionSettingsResponse(
            settings?.GlobalCommissionRate ?? 0.20m);
    }
}
