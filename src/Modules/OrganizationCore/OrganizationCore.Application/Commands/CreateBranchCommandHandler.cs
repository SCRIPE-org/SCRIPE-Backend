using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Handler for CreateBranchCommand
/// </summary>
public sealed class CreateBranchCommandHandler : IRequestHandler<CreateBranchCommand, Result<string>>
{
    private readonly IBranchRepository _repository;
    private readonly IBusinessUnitRepository _businessUnitRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;

    public CreateBranchCommandHandler(
        IBranchRepository repository,
        IBusinessUnitRepository businessUnitRepository,
        IIdEncryptionService idEncryption,
        IOrganizationCoreUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker)
    {
        _repository = repository;
        _businessUnitRepository = businessUnitRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
    }

    public async Task<Result<string>> Handle(CreateBranchCommand request, CancellationToken ct)
    {
        var businessUnitId = _idEncryption.TryDecrypt(request.BusinessUnitId);
        if (businessUnitId is null || businessUnitId == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("businessUnit") }]);
        }

        var tenantId = _currentUser.TenantId ?? Guid.Empty;
        var maxBranches = await _featureChecker.GetLimitAsync(tenantId, "OrganizationCore.Branches.MaxPerTenant", ct);
        if (maxBranches >= 0)
        {
            var currentCount = await _repository.CountAsync(x => x.TenantId == tenantId && !x.IsDeleted, ct);
            if (currentCount >= maxBranches)
            {
                return Error.Validation(ErrorCodes.ValidationFailed, $"Maximum branches limit reached ({maxBranches}).");
            }
        }

        var businessUnit = await _businessUnitRepository.GetByIdAsync(businessUnitId.Value, ct);
        if (businessUnit == null || businessUnit.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("businessUnit"));
        }

        var entity = new Branch
        {
            TenantId = _currentUser.TenantId,
            Name = request.Name,
            BusinessUnitId = businessUnitId.Value,
            TimeZone = request.TimeZone,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}