using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Search;
using Core.Domain.Abstractions;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Services;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Handler for CreateBranchCommand
/// </summary>
public sealed class CreateBranchCommandHandler
    : IRequestHandler<CreateBranchCommand, Result<string>>
{
    private readonly IBranchRepository _repository;
    private readonly IBusinessUnitRepository _businessUnitRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker _featureChecker;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public CreateBranchCommandHandler(
        IBranchRepository repository,
        IBusinessUnitRepository businessUnitRepository,
        IIdEncryptionService idEncryption,
        IOrganizationCoreUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IFeatureChecker featureChecker,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _businessUnitRepository = businessUnitRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<string>> Handle(CreateBranchCommand request, CancellationToken ct)
    {
        if (!MultilingualSearchNormalizer.TryNormalize(request.Name, out var normalizedName))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Branch name is outside the supported search-text bounds."
            );
        }

        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        if (
            !await OrganizationBranchScopeHelper.HasTenantWideScopeAsync(
                _scopeResolver,
                _currentUser,
                ct,
                tenantId.Value
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["entity.accessDenied", new { entity = _l.Entity("branch") }]
            );
        }

        var businessUnitId = _idEncryption.TryDecrypt(request.BusinessUnitId);
        if (businessUnitId is null || businessUnitId == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("businessUnit") }]
            );
        }

        var maxBranches = await _featureChecker.GetLimitAsync(
            tenantId.Value,
            "OrganizationCore.Branches.MaxPerTenant",
            ct
        );
        if (maxBranches >= 0)
        {
            var currentCount = await _repository.CountAsync(
                x => x.TenantId == tenantId && !x.IsDeleted,
                ct
            );
            if (currentCount >= maxBranches)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    $"Maximum branches limit reached ({maxBranches})."
                );
            }
        }

        var businessUnit = await _businessUnitRepository.GetByIdAsync(businessUnitId.Value, ct);
        if (businessUnit == null || businessUnit.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("businessUnit"));
        }

        if (businessUnit.TenantId != tenantId.Value)
        {
            return Error.Forbidden(
                ErrorCodes.TenantAccessDenied,
                _l["entity.accessDenied", new { entity = _l.Entity("businessUnit") }]
            );
        }

        var entity = new Branch
        {
            TenantId = tenantId.Value,
            Name = request.Name,
            NormalizedSearchName = normalizedName.Value,
            SearchProfileVersion = normalizedName.ProfileVersion,
            BusinessUnitId = businessUnitId.Value,
            TimeZone = request.TimeZone,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
