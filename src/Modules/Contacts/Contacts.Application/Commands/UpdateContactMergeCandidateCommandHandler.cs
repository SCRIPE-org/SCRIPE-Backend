using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Contacts.Application.Abstractions;
using Contacts.Domain.Interfaces;

namespace Contacts.Application.Commands;

/// <summary>
/// Handler for UpdateMergeCandidateCommand
/// </summary>
public sealed class UpdateMergeCandidateCommandHandler
    : IRequestHandler<UpdateMergeCandidateCommand, Result>
{
    private readonly IMergeCandidateRepository _repository;
    private readonly IContactRepository _contactRepository;
    private readonly IContactsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public UpdateMergeCandidateCommandHandler(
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

    public async Task<Result> Handle(UpdateMergeCandidateCommand request, CancellationToken ct)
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
                _l["entity.invalidId", new { entity = _l.Entity("contactMergeCandidate") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted || entity.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("contactMergeCandidate"));
        }

        // Self-reference guard: a contact can never be recorded as its own merge duplicate.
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

        entity.PrimaryContactId = request.PrimaryContactId;
        entity.DuplicateContactId = request.DuplicateContactId;
        entity.Status = request.Status;
        entity.MatchScore = request.MatchScore;
        entity.Reason = request.Reason;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
