using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;

namespace Marketplace.Application.Queries;

/// <summary>Returns the current platform-wide marketplace commission settings.</summary>
/// <summary>
/// Represents the GetMarketplaceCommissionSettingsQuery type.
/// </summary>
public sealed record GetMarketplaceCommissionSettingsQuery
    : IQuery<Result<MarketplaceCommissionSettingsResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Marketplace.Enabled";
}

/// <summary>
/// Represents the MarketplaceCommissionSettingsResponse type.
/// </summary>
public sealed record MarketplaceCommissionSettingsResponse(decimal GlobalCommissionRate);

/// <summary>
/// Represents the GetMarketplaceCommissionSettingsQueryHandler type.
/// </summary>
public sealed class GetMarketplaceCommissionSettingsQueryHandler(
    IMarketplaceCommissionSettingsRepository settingsRepo
)
    : IRequestHandler<
        GetMarketplaceCommissionSettingsQuery,
        Result<MarketplaceCommissionSettingsResponse>
    >
{
    public async Task<Result<MarketplaceCommissionSettingsResponse>> Handle(
        GetMarketplaceCommissionSettingsQuery request,
        CancellationToken ct
    )
    {
        var settings = await settingsRepo.GetAsync(ct);
        return Result.Success(
            new MarketplaceCommissionSettingsResponse(settings?.GlobalCommissionRate ?? 0.20m)
        );
    }
}
