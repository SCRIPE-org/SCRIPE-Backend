using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Handler for UpdateDepartmentCommand
/// </summary>
public sealed class UpdateDepartmentCommandHandler : IRequestHandler<UpdateDepartmentCommand, Result>
{
    private readonly IDepartmentRepository _repository;
    private readonly IBranchRepository _branchRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateDepartmentCommandHandler(
        IDepartmentRepository repository,
        IBranchRepository branchRepository,
        IIdEncryptionService idEncryption,
        IOrganizationCoreUnitOfWork unitOfWork,
        ILocalizer localizer)
    {
        _repository = repository;
        _branchRepository = branchRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateDepartmentCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("department") }]);
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("department"));
        }

        var branch = await _branchRepository.GetByIdAsync(request.BranchId, ct);
        if (branch == null || branch.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("branch"));
        }

        if (request.ParentDepartmentId.HasValue)
        {
            var parent = await _repository.GetByIdAsync(request.ParentDepartmentId.Value, ct);
            if (parent == null || parent.IsDeleted)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("department"));
            }
        }

        entity.Name = request.Name;
        entity.BranchId = request.BranchId;
        entity.ParentDepartmentId = request.ParentDepartmentId;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}