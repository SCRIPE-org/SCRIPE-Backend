using AstraFlow.Mediator;
using Contacts.Application.Abstractions;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;

namespace Contacts.Application.Commands;

/// <summary>
/// Handler for UpdateContactRelationshipCommand
/// </summary>
public sealed class UpdateContactRelationshipCommandHandler
    : IRequestHandler<UpdateContactRelationshipCommand, Result>
{
    private readonly IContactRelationshipRepository _repository;
    private readonly IContactRepository _partyRepository;
    private readonly IContactsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public UpdateContactRelationshipCommandHandler(
        IContactRelationshipRepository repository,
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

    public async Task<Result> Handle(UpdateContactRelationshipCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        if (!Enum.IsDefined(request.RelationshipType))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Unsupported Contact relationship type."
            );
        }

        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("contactRelationship") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted || entity.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("contactRelationship"));
        }

        // Self-reference guard: a party can never have a relationship with itself.
        if (request.SourceContactId == request.TargetContactId)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "A party cannot have a relationship with itself."
            );
        }

        var sourceParty = await _partyRepository.GetByIdAsync(request.SourceContactId, ct);
        if (sourceParty == null || sourceParty.IsDeleted || sourceParty.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        var targetParty = await _partyRepository.GetByIdAsync(request.TargetContactId, ct);
        if (targetParty == null || targetParty.IsDeleted || targetParty.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        if (
            request.RelationshipType == Domain.Enums.ContactRelationshipType.Guardian
            && (
                sourceParty.Type == Domain.Enums.ContactType.Organization
                || targetParty.Type == Domain.Enums.ContactType.Organization
            )
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "A Guardian relationship requires both parties to be of type Person."
            );
        }

        entity.SourceContactId = request.SourceContactId;
        entity.TargetContactId = request.TargetContactId;
        entity.RelationshipType = request.RelationshipType;
        entity.ValidFrom = request.ValidFrom;
        entity.ValidTo = request.ValidTo;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
