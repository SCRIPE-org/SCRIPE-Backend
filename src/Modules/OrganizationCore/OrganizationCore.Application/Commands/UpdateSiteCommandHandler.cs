using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Handler for UpdateSiteCommand
/// </summary>
public sealed class UpdateSiteCommandHandler : IRequestHandler<UpdateSiteCommand, Result>
{
    private readonly ISiteRepository _repository;
    private readonly IBranchRepository _branchRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateSiteCommandHandler(
        ISiteRepository repository,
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

    public async Task<Result> Handle(UpdateSiteCommand request, CancellationToken ct)
    {
        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("site") }]);
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("site"));
        }

        var branch = await _branchRepository.GetByIdAsync(request.BranchId, ct);
        if (branch == null || branch.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("branch"));
        }

        entity.Name = request.Name;
        entity.BranchId = request.BranchId;
        entity.Address = request.Address;
        entity.TimeZone = request.TimeZone;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}