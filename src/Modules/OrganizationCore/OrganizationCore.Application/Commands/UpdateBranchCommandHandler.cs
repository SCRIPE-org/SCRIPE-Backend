using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Search;
using Core.Domain.Abstractions;
using OrganizationCore.Application.Abstractions;
using OrganizationCore.Application.Services;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Handler for UpdateBranchCommand
/// </summary>
public sealed class UpdateBranchCommandHandler : IRequestHandler<UpdateBranchCommand, Result>
{
    private readonly IBranchRepository _repository;
    private readonly IBusinessUnitRepository _businessUnitRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOrganizationCoreUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public UpdateBranchCommandHandler(
        IBranchRepository repository,
        IBusinessUnitRepository businessUnitRepository,
        IIdEncryptionService idEncryption,
        IOrganizationCoreUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _businessUnitRepository = businessUnitRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result> Handle(UpdateBranchCommand request, CancellationToken ct)
    {
        if (!MultilingualSearchNormalizer.TryNormalize(request.Name, out var normalizedName))
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Branch name is outside the supported search-text bounds."
            );
        }

        var decrypted = _idEncryption.TryDecrypt(request.Id);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("branch") }]
            );
        }
        var id = decrypted.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("branch"));
        }

        // Same-shape guard as the fixed Compliance F-35 defect: the ambient tenant filter
        // intentionally lets a null-tenant (global/shared) row pass through for every tenant, so
        // it alone does not stop a tenant-scoped caller from mutating a row that isn't theirs.
        if (_currentUser.TenantId.HasValue)
        {
            if (entity.TenantId != _currentUser.TenantId)
            {
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    _l["entity.accessDenied", new { entity = _l.Entity("branch") }]
                );
            }
        }
        else if (!_currentUser.IsSuperAdmin)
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
                entity.Id,
                ct,
                entity.TenantId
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

        if (
            entity.BusinessUnitId != businessUnitId.Value
            && !await OrganizationBranchScopeHelper.HasTenantWideScopeAsync(
                _scopeResolver,
                _currentUser,
                ct,
                entity.TenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["entity.accessDenied", new { entity = _l.Entity("branch") }]
            );
        }

        var businessUnit = await _businessUnitRepository.GetByIdAsync(businessUnitId.Value, ct);
        if (businessUnit == null || businessUnit.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("businessUnit"));
        }

        var expectedTenantId = _currentUser.TenantId ?? entity.TenantId;
        if (businessUnit.TenantId != expectedTenantId)
        {
            return Error.Forbidden(
                ErrorCodes.TenantAccessDenied,
                _l["entity.accessDenied", new { entity = _l.Entity("businessUnit") }]
            );
        }

        entity.Name = request.Name;
        entity.NormalizedSearchName = normalizedName.Value;
        entity.SearchProfileVersion = normalizedName.ProfileVersion;
        entity.BusinessUnitId = businessUnitId.Value;
        entity.TimeZone = request.TimeZone;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
