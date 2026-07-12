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
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreateMergeCandidateCommandHandler(
        IMergeCandidateRepository repository,
        IIdEncryptionService idEncryption,
        IPartyKernelUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(CreateMergeCandidateCommand request, CancellationToken ct)
    {
        var entity = new MergeCandidate
        {
            TenantId = _currentUser.TenantId,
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