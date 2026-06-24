using Entitlements.Application.Commands.Billing.RemoveTenantGateway;
using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Domain.Interfaces;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Commands.Billing.RemoveTenantGateway;

/// <summary>
/// Handles the execution of the <see cref="RemoveTenantGateway"/> command.
/// </summary>
public sealed class RemoveTenantGatewayCommandHandler : IRequestHandler<RemoveTenantGatewayCommand, Result>
{
    private readonly ITenantPaymentGatewayRepository _repository;
    private readonly IEntitlementsUnitOfWork _uow;

    public RemoveTenantGatewayCommandHandler(
        ITenantPaymentGatewayRepository repository,
        IEntitlementsUnitOfWork uow)
    {
        _repository = repository;
        _uow = uow;
    }

    public async Task<Result> Handle(RemoveTenantGatewayCommand request, CancellationToken ct)
    {
        var existingConfigs = await _repository.GetByTenantAsync(request.TenantId, ct);
        var existingConfig = existingConfigs.FirstOrDefault(g => g.Gateway == request.GatewayType);

        if (existingConfig is null)
            return Result.Success();

        _repository.Delete(existingConfig);
        await _uow.SaveChangesAsync(ct);

        return Result.Success();
    }
}
