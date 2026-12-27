using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Contacts.Application.Abstractions;
using Contacts.Domain.Entities;
using Contacts.Domain.Interfaces;

namespace Contacts.Application.Commands;

/// <summary>
/// Handler for CreateMergeCandidateCommand
/// </summary>
public sealed class CreateMergeCandidateCommandHandler
    : IRequestHandler<CreateMergeCandidateCommand, Result<Guid>>
{
    private readonly IMergeCandidateRepository _repository;
    private readonly IContactRepository _contactRepository;
    private readonly IContactsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreateMergeCandidateCommandHandler(
        IMergeCandidateRepository repository,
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
        CreateMergeCandidateCommand request,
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

        // Self-reference guard: a contact can never be recorded as its own merge duplicate.
        // Checked before any DB round trip, same ordering as the analogous fallback
        // self-reference guard in UpdateEditionCommandHandler.
        if (request.PrimaryContactId == request.DuplicateContactId)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "A contact cannot be recorded as its own merge duplicate."
            );
        }

        var primaryContact = await _contactRepository.GetByIdAsync(request.PrimaryContactId, ct);
        if (primaryContact == null || primaryContact.IsDeleted || primaryContact.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("contact"));
        }

        var duplicateContact = await _contactRepository.GetByIdAsync(request.DuplicateContactId, ct);
        if (
            duplicateContact == null
            || duplicateContact.IsDeleted
            || duplicateContact.TenantId != tenantId
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("contact"));
        }

        var entity = new ContactMergeCandidate
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PrimaryContactId = request.PrimaryContactId,
            DuplicateContactId = request.DuplicateContactId,
            Status = request.Status,
            MatchScore = request.MatchScore,
            Reason = request.Reason,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return entity.Id;
    }
}
