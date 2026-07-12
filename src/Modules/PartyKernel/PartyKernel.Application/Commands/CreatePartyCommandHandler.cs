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
/// Handler for CreatePartyCommand
/// </summary>
public sealed class CreatePartyCommandHandler : IRequestHandler<CreatePartyCommand, Result<string>>
{
    private readonly IPartyRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreatePartyCommandHandler(
        IPartyRepository repository,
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

    public async Task<Result<string>> Handle(CreatePartyCommand request, CancellationToken ct)
    {
        var entity = new Party
        {
            TenantId = _currentUser.TenantId,
            Type = request.Type,
            DisplayName = request.DisplayName,
            LinkedAdminId = request.LinkedAdminId,
            LinkedUserId = request.LinkedUserId,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}