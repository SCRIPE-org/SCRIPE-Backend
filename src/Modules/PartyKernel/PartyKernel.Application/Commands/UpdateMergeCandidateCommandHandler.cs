using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Handler for UpdateMergeCandidateCommand
/// </summary>
public sealed class UpdateMergeCandidateCommandHandler
    : IRequestHandler<UpdateMergeCandidateCommand, Result>
{
    private readonly IMergeCandidateRepository _repository;
    private readonly IPartyRepository _partyRepository;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public UpdateMergeCandidateCommandHandler(
        IMergeCandidateRepository repository,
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
                _l["entity.invalidId", new { entity = _l.Entity("mergeCandidate") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted || entity.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("mergeCandidate"));
        }

        // Self-reference guard: a party can never be recorded as its own merge duplicate.
        if (request.PrimaryPartyId == request.DuplicatePartyId)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "A party cannot be recorded as its own merge duplicate."
            );
        }

        var primaryParty = await _partyRepository.GetByIdAsync(request.PrimaryPartyId, ct);
        if (primaryParty == null || primaryParty.IsDeleted || primaryParty.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        var duplicateParty = await _partyRepository.GetByIdAsync(request.DuplicatePartyId, ct);
        if (
            duplicateParty == null
            || duplicateParty.IsDeleted
            || duplicateParty.TenantId != tenantId
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        entity.PrimaryPartyId = request.PrimaryPartyId;
        entity.DuplicatePartyId = request.DuplicatePartyId;
        entity.Status = request.Status;
        entity.MatchScore = request.MatchScore;
        entity.Reason = request.Reason;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
