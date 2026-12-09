using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Services;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Handler for CreateSiteCommand
/// </summary>
public sealed class CreateSiteCommandHandler : IRequestHandler<CreateSiteCommand, Result<string>>
{
    private readonly ISiteRepository _repository;
    private readonly IBranchRepository _branchRepository;
    private readonly IBusinessUnitRepository _businessUnitRepository;
    private readonly ILegalEntityRepository _legalEntityRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly IFeatureChecker? _featureChecker;

    public CreateSiteCommandHandler(
        ISiteRepository repository,
        IBranchRepository branchRepository,
        IBusinessUnitRepository businessUnitRepository,
        ILegalEntityRepository legalEntityRepository,
        IIdEncryptionService idEncryption,
        IOrganizationCoreUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IFeatureChecker? featureChecker = null
    )
    {
        _repository = repository;
        _branchRepository = branchRepository;
        _businessUnitRepository = businessUnitRepository;
        _legalEntityRepository = legalEntityRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
        _featureChecker = featureChecker;
    }

    public async Task<Result<string>> Handle(CreateSiteCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        Guid resolvedBranchId;
        if (!string.IsNullOrWhiteSpace(request.BranchId) && request.BranchId != "default")
        {
            var branchId = _idEncryption.TryDecrypt(request.BranchId);
            if (branchId is null || branchId == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["entity.invalidId", new { entity = _l.Entity("branch") }]
                );
            }

            var branch = await _branchRepository.GetByIdAsync(branchId.Value, ct);
            if (branch == null || branch.IsDeleted)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("branch"));
            }

            if (branch.TenantId != tenantId.Value)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    _l["entity.accessDenied", new { entity = _l.Entity("branch") }]
                );
            }

            if (
                !await OrganizationBranchScopeHelper.CanAccessBranchAsync(
                    _scopeResolver,
                    _currentUser,
                    branch.Id,
                    ct,
                    tenantId.Value
                )
            )
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    _l["entity.accessDenied", new { entity = _l.Entity("site") }]
                );
            }

            resolvedBranchId = branch.Id;
        }
        else
        {
            if (_scopeResolver is null)
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    _l["entity.accessDenied", new { entity = _l.Entity("site") }]
                );
            }

            var hasTenantWideScope = await OrganizationBranchScopeHelper.HasTenantWideScopeAsync(
                _scopeResolver,
                _currentUser,
                ct,
                tenantId.Value
            );

            if (!hasTenantWideScope)
            {
                // Fail closed for branch-scoped actors: resolve ONLY a single unambiguous
                // accessible branch, never auto-creating tenant org topology.
                var distinctBranchIds = await _branchRepository.GetDistinctIdsAsync(ct);
                if (distinctBranchIds is null)
                {
                    var (pageItems, _) = await _branchRepository.GetPagedAsync(1, 100, null, ct);
                    distinctBranchIds = pageItems
                        .Where(b => b.TenantId == tenantId.Value && !b.IsDeleted)
                        .Select(b => b.Id)
                        .Distinct()
                        .ToArray();
                }

                if (distinctBranchIds.Count == 0)
                {
                    return Error.Forbidden(
                        ErrorCodes.Forbidden,
                        _l["entity.accessDenied", new { entity = _l.Entity("site") }]
                    );
                }

                var accessible = await _scopeResolver.GetAccessibleBranchIdsAsync(
                    tenantId.Value,
                    distinctBranchIds,
                    OrganizationBranchScopeHelper.BranchOverridePermission,
                    ct
                );
                if (accessible.Count == 0)
                {
                    return Error.Forbidden(
                        ErrorCodes.Forbidden,
                        _l["entity.accessDenied", new { entity = _l.Entity("site") }]
                    );
                }

                if (accessible.Count > 1)
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "BranchId is required when multiple operational branches are accessible."
                    );
                }

                resolvedBranchId = accessible.First();
            }
            else
            {
                // Auto-resolve to tenant's first active branch if available
                var (branches, total) = await _branchRepository.GetPagedAsync(1, 1, null, ct);
                if (total > 0 && branches.Count > 0 && branches[0].TenantId == tenantId.Value)
                {
                    resolvedBranchId = branches[0].Id;
                }
                else
                {
                    if (_featureChecker is null)
                    {
                        return Error.Forbidden(
                            ErrorCodes.Forbidden,
                            _l["entity.accessDenied", new { entity = _l.Entity("branch") }]
                        );
                    }

                    var maxBranches = await _featureChecker.GetLimitAsync(
                        tenantId.Value,
                        "OrganizationCore.Branches.MaxPerTenant",
                        ct
                    );
                    if (maxBranches >= 0)
                    {
                        var currentCount = await _branchRepository.CountAsync(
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

                    // Auto-provision default organization backbone for tenant: LegalEntity -> BusinessUnit -> Branch
                    var (bus, buCount) = await _businessUnitRepository.GetPagedAsync(
                        1,
                        1,
                        null,
                        ct
                    );
                    Guid buId;
                    if (buCount > 0 && bus.Count > 0 && bus[0].TenantId == tenantId.Value)
                    {
                        buId = bus[0].Id;
                    }
                    else
                    {
                        var (les, leCount) = await _legalEntityRepository.GetPagedAsync(
                            1,
                            1,
                            null,
                            ct
                        );
                        Guid leId;
                        if (leCount > 0 && les.Count > 0 && les[0].TenantId == tenantId.Value)
                        {
                            leId = les[0].Id;
                        }
                        else
                        {
                            var defaultLe = new LegalEntity
                            {
                                TenantId = tenantId.Value,
                                Name = "Main Organization",
                                Country = "US",
                                DefaultTimeZone = request.TimeZone ?? "UTC",
                            };
                            await _legalEntityRepository.AddAsync(defaultLe, ct);
                            leId = defaultLe.Id;
                        }

                        var defaultBu = new BusinessUnit
                        {
                            TenantId = tenantId.Value,
                            LegalEntityId = leId,
                            Name = "Main Business Unit",
                        };
                        await _businessUnitRepository.AddAsync(defaultBu, ct);
                        buId = defaultBu.Id;
                    }

                    var defaultBranch = new Branch
                    {
                        TenantId = tenantId.Value,
                        BusinessUnitId = buId,
                        Name = "Main Branch",
                        TimeZone = request.TimeZone ?? "UTC",
                    };
                    await _branchRepository.AddAsync(defaultBranch, ct);
                    resolvedBranchId = defaultBranch.Id;
                }
            }
        }

        var entity = new Site
        {
            TenantId = tenantId.Value,
            Name = request.Name,
            BranchId = resolvedBranchId,
            Address = request.Address,
            TimeZone = request.TimeZone,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
