using AstraFlow.Mediator;
using Contacts.Application.Abstractions;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;

namespace Contacts.Application.Commands;

/// <summary>
/// Handler for UpdateContactPointCommand
/// </summary>
public sealed class UpdateContactPointCommandHandler
    : IRequestHandler<UpdateContactPointCommand, Result>
{
    private readonly IContactPointRepository _repository;
    private readonly IContactRepository _partyRepository;
    private readonly IContactsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public UpdateContactPointCommandHandler(
        IContactPointRepository repository,
        IContactRepository partyRepository,
        IContactsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _partyRepository = partyRepository;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(UpdateContactPointCommand request, CancellationToken ct)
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

        var party = await _partyRepository.GetByIdAsync(request.ContactId, ct);
        if (party == null || party.IsDeleted || !party.IsActive || party.TenantId != tenantId.Value)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        entity.ContactId = request.ContactId;
        entity.Type = request.Type;
        entity.Value = request.Value;
        entity.IsPrimary = request.IsPrimary;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
