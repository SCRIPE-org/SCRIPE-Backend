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
    private readonly IContactRepository _contactRepository;
    private readonly IContactsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreateContactRelationshipCommandHandler(
        IContactRelationshipRepository repository,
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

    public async Task<Result<Guid>> Handle(
        CreateContactRelationshipCommand request,
        CancellationToken ct
    )
    {
        // Guard against a null tenant context (e.g. a platform Super User who hasn't drilled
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

        // Self-reference guard: a contact can never have a relationship with itself.
        if (request.SourceContactId == request.TargetContactId)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "A contact cannot have a relationship with itself."
            );
        }

        var sourceContact = await _contactRepository.GetByIdAsync(request.SourceContactId, ct);
        if (sourceContact == null || sourceContact.IsDeleted || sourceContact.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("contact"));
        }

        var targetContact = await _contactRepository.GetByIdAsync(request.TargetContactId, ct);
        if (targetContact == null || targetContact.IsDeleted || targetContact.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("contact"));
        }

        if (
            request.RelationshipType == Domain.Enums.ContactRelationshipType.Guardian
            && (
                sourceContact.Type == Domain.Enums.ContactType.Organization
                || targetContact.Type == Domain.Enums.ContactType.Organization
            )
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "A Guardian relationship requires both contacts to be of type Person."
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
