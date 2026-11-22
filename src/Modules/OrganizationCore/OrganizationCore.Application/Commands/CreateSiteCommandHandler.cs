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

    public CreateSiteCommandHandler(
        ISiteRepository repository,
        IBranchRepository branchRepository,
        IBusinessUnitRepository businessUnitRepository,
        ILegalEntityRepository legalEntityRepository,
        IIdEncryptionService idEncryption,
        IOrganizationCoreUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser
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
            resolvedBranchId = branch.Id;
        }
        else
        {
            // Auto-resolve to tenant's first active branch if available
            var (branches, total) = await _branchRepository.GetPagedAsync(1, 1, null, ct);
            if (total > 0 && branches.Count > 0)
            {
                resolvedBranchId = branches[0].Id;
            }
            else
            {
                // Auto-provision default organization backbone for tenant: LegalEntity -> BusinessUnit -> Branch
                var (bus, buCount) = await _businessUnitRepository.GetPagedAsync(1, 1, null, ct);
                Guid buId;
                if (buCount > 0 && bus.Count > 0)
                {
                    buId = bus[0].Id;
                }
                else
                {
                    var (les, leCount) = await _legalEntityRepository.GetPagedAsync(1, 1, null, ct);
                    Guid leId;
                    if (leCount > 0 && les.Count > 0)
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
