using AstraFlow.Mediator;
using Contacts.Application.Abstractions;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;

namespace Contacts.Application.Commands;

/// <summary>
/// Handler for DeleteContactCommand
/// </summary>
public sealed class DeleteContactCommandHandler : IRequestHandler<DeleteContactCommand, Result>
{
    private readonly IContactRepository _repository;
    private readonly IContactsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly IContactTenantUsageStore _contactUsage;
    private readonly ICurrentUser _currentUser;
    private readonly IQuotaCounterService? _quotaCounterService;

    public DeleteContactCommandHandler(
        IContactRepository repository,
        IContactsUnitOfWork unitOfWork,
        ILocalizer localizer,
        IContactTenantUsageStore contactUsage,
        ICurrentUser currentUser,
        IQuotaCounterService? quotaCounterService = null
    )
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _contactUsage = contactUsage;
        _currentUser = currentUser;
        _quotaCounterService = quotaCounterService;
    }

    public async Task<Result> Handle(DeleteContactCommand request, CancellationToken ct)
    {
        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("contact") }]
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
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("contact"));
        }

        if (!entity.TenantId.HasValue || entity.TenantId.Value != tenantId.Value)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("contact"));
        }

        await _contactUsage.ReleaseAsync(tenantId.Value, ct);

        _repository.Delete(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        if (_quotaCounterService is not null)
        {
            await _quotaCounterService.DecrementUsedAsync(
                tenantId.Value,
                QuotaResourceTypes.Contact,
                ct
            );
        }

        return Result.Success();
    }
}
