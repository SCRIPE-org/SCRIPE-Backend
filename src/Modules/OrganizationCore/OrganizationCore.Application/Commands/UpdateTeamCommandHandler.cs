using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Handler for UpdateTeamCommand
/// </summary>
public sealed class UpdateTeamCommandHandler : IRequestHandler<UpdateTeamCommand, Result>
{
    private readonly ITeamRepository _repository;
    private readonly IDepartmentRepository _departmentRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateTeamCommandHandler(
        ITeamRepository repository,
        IDepartmentRepository departmentRepository,
        IIdEncryptionService idEncryption,
        IOrganizationCoreUnitOfWork unitOfWork,
        ILocalizer localizer)
    {
        _repository = repository;
        _departmentRepository = departmentRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateTeamCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("team") }]);
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("team"));
        }

        var department = await _departmentRepository.GetByIdAsync(request.DepartmentId, ct);
        if (department == null || department.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("department"));
        }

        entity.Name = request.Name;
        entity.DepartmentId = request.DepartmentId;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}