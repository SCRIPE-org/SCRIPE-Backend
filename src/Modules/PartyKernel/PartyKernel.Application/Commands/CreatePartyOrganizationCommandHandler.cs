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
/// Handler for CreatePartyOrganizationCommand
/// </summary>
public sealed class CreatePartyOrganizationCommandHandler : IRequestHandler<CreatePartyOrganizationCommand, Result<string>>
{
    private readonly IPartyOrganizationRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IPartyKernelUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreatePartyOrganizationCommandHandler(
        IPartyOrganizationRepository repository,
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

    public async Task<Result<string>> Handle(CreatePartyOrganizationCommand request, CancellationToken ct)
    {
        var entity = new PartyOrganization
        {
            TenantId = _currentUser.TenantId,
            PartyId = request.PartyId,
            LegalName = request.LegalName,
            TaxId = request.TaxId,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}