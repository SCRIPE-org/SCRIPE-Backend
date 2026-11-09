using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Handler for UpdatePartyRelationshipCommand
/// </summary>
public sealed class UpdatePartyRelationshipCommandHandler
    : IRequestHandler<UpdatePartyRelationshipCommand, Result>
{
    private readonly IPartyRelationshipRepository _repository;
    private readonly IPartyRepository _partyRepository;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public UpdatePartyRelationshipCommandHandler(
        IPartyRelationshipRepository repository,
        IPartyRepository partyRepository,
        IPartyKernelUnitOfWork unitOfWork,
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

    public async Task<Result> Handle(UpdatePartyRelationshipCommand request, CancellationToken ct)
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
                "Unsupported Party relationship type."
            );
        }

        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("partyRelationship") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted || entity.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("partyRelationship"));
        }

        // Self-reference guard: a party can never have a relationship with itself.
        if (request.SourcePartyId == request.TargetPartyId)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "A party cannot have a relationship with itself."
            );
        }

        var sourceParty = await _partyRepository.GetByIdAsync(request.SourcePartyId, ct);
        if (sourceParty == null || sourceParty.IsDeleted || sourceParty.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        var targetParty = await _partyRepository.GetByIdAsync(request.TargetPartyId, ct);
        if (targetParty == null || targetParty.IsDeleted || targetParty.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        if (
            request.RelationshipType == Domain.Enums.PartyRelationshipType.Guardian
            && (
                sourceParty.Type == Domain.Enums.PartyType.Organization
                || targetParty.Type == Domain.Enums.PartyType.Organization
            )
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "A Guardian relationship requires both parties to be of type Person."
            );
        }

        entity.SourcePartyId = request.SourcePartyId;
        entity.TargetPartyId = request.TargetPartyId;
        entity.RelationshipType = request.RelationshipType;
        entity.ValidFrom = request.ValidFrom;
        entity.ValidTo = request.ValidTo;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
