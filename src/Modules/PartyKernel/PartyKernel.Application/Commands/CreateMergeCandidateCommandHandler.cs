using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Handler for CreateMergeCandidateCommand
/// </summary>
public sealed class CreateMergeCandidateCommandHandler : IRequestHandler<CreateMergeCandidateCommand, Result<string>>
{
    private readonly IMergeCandidateRepository _repository;
    private readonly IPartyRepository _partyRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreateMergeCandidateCommandHandler(
        IMergeCandidateRepository repository,
        IPartyRepository partyRepository,
        IIdEncryptionService idEncryption,
        IPartyKernelUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser)
    {
        _repository = repository;
        _partyRepository = partyRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(CreateMergeCandidateCommand request, CancellationToken ct)
    {
        // Guard against a null tenant context (e.g. a platform Super Admin who hasn't drilled
        // into/impersonated a tenant): BaseDbContext's global tenant query filter treats a NULL
        // TenantId row as visible to every tenant, so skipping this turns a missing guard into
        // a live cross-tenant leak. Must run before any entity construction (and before any
        // other logic in this method).
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        // Self-reference guard: a party can never be recorded as its own merge duplicate.
        // Checked before any DB round trip, same ordering as the analogous fallback
        // self-reference guard in UpdateEditionCommandHandler.
        if (request.PrimaryPartyId == request.DuplicatePartyId)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "A party cannot be recorded as its own merge duplicate.");
        }

        var primaryParty = await _partyRepository.GetByIdAsync(request.PrimaryPartyId, ct);
        if (primaryParty == null || primaryParty.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        var duplicateParty = await _partyRepository.GetByIdAsync(request.DuplicatePartyId, ct);
        if (duplicateParty == null || duplicateParty.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("party"));
        }

        var entity = new MergeCandidate
        {
            TenantId = tenantId,
            PrimaryPartyId = request.PrimaryPartyId,
            DuplicatePartyId = request.DuplicatePartyId,
            Status = request.Status,
            MatchScore = request.MatchScore,
            Reason = request.Reason,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}