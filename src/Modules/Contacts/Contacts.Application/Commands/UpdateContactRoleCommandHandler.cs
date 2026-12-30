using AstraFlow.Mediator;
using Contacts.Application.Abstractions;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;

namespace Contacts.Application.Commands;

/// <summary>
/// Handler for UpdateContactRoleCommand
/// </summary>
public sealed class UpdateContactRoleCommandHandler
    : IRequestHandler<UpdateContactRoleCommand, Result>
{
    private readonly IContactRoleRepository _repository;
    private readonly IContactRepository _contactRepository;
    private readonly IContactsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public UpdateContactRoleCommandHandler(
        IContactRoleRepository repository,
        IContactRepository contactRepository,
        IContactsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _contactRepository = contactRepository;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(UpdateContactRoleCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("contactRole") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted || entity.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("contactRole"));
        }

        var contact = await _contactRepository.GetByIdAsync(request.ContactId, ct);
        if (contact == null || contact.IsDeleted || contact.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("contact"));
        }

        entity.ContactId = request.ContactId;
        entity.RoleType = request.RoleType;
        entity.ValidFrom = request.ValidFrom;
        entity.ValidTo = request.ValidTo;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
