using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

/// <summary>
/// Handler for CreateQualificationCommand
/// </summary>
public sealed class CreateQualificationCommandHandler : IRequestHandler<CreateQualificationCommand, Result<string>>
{
    private readonly IQualificationRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    public CreateQualificationCommandHandler(
        IQualificationRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
    }

    public async Task<Result<string>> Handle(CreateQualificationCommand request, CancellationToken ct)
    {
        var entity = new Qualification
        {
            TenantId = _currentUser.TenantId,
            StaffMemberId = request.StaffMemberId,
            Title = request.Title,
            Institution = request.Institution,
            AwardedOn = request.AwardedOn,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
