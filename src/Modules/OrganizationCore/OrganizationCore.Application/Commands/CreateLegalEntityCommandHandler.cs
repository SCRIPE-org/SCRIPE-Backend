using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Handler for CreateLegalEntityCommand
/// </summary>
public sealed class CreateLegalEntityCommandHandler
    : IRequestHandler<CreateLegalEntityCommand, Result<string>>
{
    private readonly ILegalEntityRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreateLegalEntityCommandHandler(
        ILegalEntityRepository repository,
        IIdEncryptionService idEncryption,
        IOrganizationCoreUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(CreateLegalEntityCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var entity = new LegalEntity
        {
            TenantId = tenantId.Value,
            Name = request.Name,
            RegistrationNumber = request.RegistrationNumber,
            Country = request.Country,
            DefaultTimeZone = request.DefaultTimeZone,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
