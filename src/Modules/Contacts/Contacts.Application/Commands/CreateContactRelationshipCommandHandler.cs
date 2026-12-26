using AstraFlow.Mediator;
using Contacts.Application.Abstractions;
using Contacts.Domain.Entities;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;

namespace Contacts.Application.Commands;

/// <summary>
/// Handler for CreateContactRelationshipCommand
/// </summary>
public sealed class CreateContactRelationshipCommandHandler
    : IRequestHandler<CreateContactRelationshipCommand, Result<Guid>>
{
    private readonly IContactRelationshipRepository _repository;
    private readonly IContactRepository _partyRepository;
    private readonly IContactsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreateContactRelationshipCommandHandler(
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

    public async Task<Result<Guid>> Handle(
        CreateContactRelationshipCommand request,
        CancellationToken ct
    )
    {
        // Guard against a null tenant context (e.g. a platform Super Admin who hasn't drilled
        // into/impersonated a tenant): BaseDbContext's global tenant query filter treats a NULL
        // TenantId row as visible to every tenant, so skipping this turns a missing guard into
        // a live cross-tenant leak. Must run before any entity construction (and before any
        // other logic in this method).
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

        var entity = new ContactRelationship
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            SourceContactId = request.SourceContactId,
            TargetContactId = request.TargetContactId,
            RelationshipType = request.RelationshipType,
            ValidFrom = request.ValidFrom,
            ValidTo = request.ValidTo,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return entity.Id;
    }
}
