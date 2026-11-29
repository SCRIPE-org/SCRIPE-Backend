using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs.Billing;
using Entitlements.Application.Queries.Billing.GetTenantGateways;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Billing.GetTenantGateways;

/// <summary>
/// Executes read operations to resolve the <see cref="GetTenantGateways"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetTenantGatewaysQueryHandler
    : IRequestHandler<GetTenantGatewaysQuery, Result<IReadOnlyList<TenantGatewayResponse>>>
{
    private readonly ITenantPaymentGatewayRepository _repository;

    public GetTenantGatewaysQueryHandler(ITenantPaymentGatewayRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<IReadOnlyList<TenantGatewayResponse>>> Handle(
        GetTenantGatewaysQuery request,
        CancellationToken ct
    )
    {
        var gateways = await _repository.GetByTenantAsync(request.TenantId, ct);

        var responses = gateways
            .Select(g => new TenantGatewayResponse(
                g.Id,
                g.Gateway,
                g.MerchantId,
                g.DisplayLabel,
                g.IsTestMode,
                g.IsEnabled,
                g.IsDefault,
                g.IsVerified,
                g.LastVerifiedAt,
                g.CreatedAt,
                g.ModifiedAt
            ))
            .ToList();

        return responses;
    }
}
