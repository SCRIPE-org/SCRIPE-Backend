using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;


/// <summary>Handler for GetTenantSubscriptionsQuery.</summary>
public sealed class GetTenantSubscriptionsQueryHandler
    : IQueryHandler<GetTenantSubscriptionsQuery, List<SubscriptionListResponse>>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;

    public GetTenantSubscriptionsQueryHandler(
        ISubscriptionRepository subscriptionRepo,
        IIdEncryptionService idEncryption,
        IMapper mapper
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _idEncryption = idEncryption;
        _mapper = mapper;
    }

    public async Task<Result<List<SubscriptionListResponse>>> Handle(
        GetTenantSubscriptionsQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, "Invalid tenant ID.");

        var subscriptions = await _subscriptionRepo.GetAllForTenantAsync(tenantId, ct);

        return _mapper.Map<List<SubscriptionListResponse>>(subscriptions);
    }
}
