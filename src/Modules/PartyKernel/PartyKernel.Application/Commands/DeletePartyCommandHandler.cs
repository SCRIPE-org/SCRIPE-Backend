using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Handler for DeletePartyCommand
/// </summary>
public sealed class DeletePartyCommandHandler : IRequestHandler<DeletePartyCommand, Result>
{
    private readonly IPartyRepository _repository;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly IPartyTenantUsageStore _partyUsage;
    private readonly ICurrentUser _currentUser;
    private readonly IQuotaCounterService? _quotaCounterService;

    public DeletePartyCommandHandler(
        IPartyRepository repository,
        IPartyKernelUnitOfWork unitOfWork,
        ILocalizer localizer,
        IPartyTenantUsageStore partyUsage,
        ICurrentUser currentUser,
        IQuotaCounterService? quotaCounterService = null
    )
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _partyUsage = partyUsage;
        _currentUser = currentUser;
        _quotaCounterService = quotaCounterService;
    }

    public async Task<Result> Handle(DeletePartyCommand request, CancellationToken ct)
    {
        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("party") }]
            );
        }

        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        if (!entity.TenantId.HasValue || entity.TenantId.Value != tenantId.Value)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        await _partyUsage.ReleaseAsync(tenantId.Value, ct);

        _repository.Delete(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        if (_quotaCounterService is not null)
        {
            await _quotaCounterService.DecrementUsedAsync(
                tenantId.Value,
                QuotaResourceTypes.Party,
                ct
            );
        }

        return Result.Success();
    }
}
