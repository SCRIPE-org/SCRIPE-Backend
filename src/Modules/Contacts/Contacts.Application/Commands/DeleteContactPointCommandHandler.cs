using AstraFlow.Mediator;
using Contacts.Application.Abstractions;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;

namespace Contacts.Application.Commands;

/// <summary>
/// Handler for DeleteContactPointCommand
/// </summary>
public sealed class DeleteContactPointCommandHandler
    : IRequestHandler<DeleteContactPointCommand, Result>
{
    private readonly IContactPointRepository _repository;
    private readonly IContactsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public DeleteContactPointCommandHandler(
        IContactPointRepository repository,
        IContactsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(DeleteContactPointCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var entity = await _repository.GetByIdAsync(request.Id, ct);
        if (entity == null || entity.IsDeleted || entity.TenantId != tenantId.Value)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("contactPoint"));
        }

        _repository.Delete(entity);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
