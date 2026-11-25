using System.Security.Cryptography;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.TenantDomain;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  REMOVE TENANT DOMAIN
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Executes the business operations for processing the <see cref="RemoveTenantDomainCommand"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class RemoveTenantDomainCommandHandler
    : IRequestHandler<RemoveTenantDomainCommand, Result>
{
    private readonly ITenantDomainRepository _domainRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly ICurrentUser? _currentUser;
    private readonly IDataScopeService? _dataScopeService;
    private readonly ITenantRepository? _tenantRepository;
    private readonly IVerifiedOriginEvaluator? _verifiedOriginEvaluator;

    /// <summary>
    /// Initializes a new instance of the <see cref="RemoveTenantDomainCommandHandler"/> class.
    /// </summary>
    public RemoveTenantDomainCommandHandler(
        ITenantDomainRepository domainRepo,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ILocalizer l,
        ICurrentUser? currentUser = null,
        IDataScopeService? dataScopeService = null,
        ITenantRepository? tenantRepository = null,
        IVerifiedOriginEvaluator? verifiedOriginEvaluator = null
    )
    {
        _domainRepo = domainRepo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _l = l;
        _currentUser = currentUser;
        _dataScopeService = dataScopeService;
        _tenantRepository = tenantRepository;
        _verifiedOriginEvaluator = verifiedOriginEvaluator;
    }

    /// <summary>
    /// Handles the remove tenant domain operation.
    /// </summary>
    public async Task<Result> Handle(RemoveTenantDomainCommand request, CancellationToken ct)
    {
        var tenantIdDecrypted = _idEncryption.TryDecrypt(request.TenantId);
        var domainIdDecrypted = _idEncryption.TryDecrypt(request.DomainId);
        if (
            tenantIdDecrypted is null
            || tenantIdDecrypted == Guid.Empty
            || domainIdDecrypted is null
            || domainIdDecrypted == Guid.Empty
        )
            return Error.NotFound(ErrorCodes.InvalidId, _l.NotFound("domain"));
        var tenantId = tenantIdDecrypted.Value;
        var domainId = domainIdDecrypted.Value;

        if (_currentUser != null && !AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser))
        {
            if (_dataScopeService != null)
            {
                var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                    "tenants.update",
                    ct
                );
                if (
                    accessibleTenantIds != null && !accessibleTenantIds.Contains(tenantId)
                    || (
                        accessibleTenantIds == null
                        && (
                            !_currentUser.TenantId.HasValue
                            || _currentUser.TenantId.Value != tenantId
                        )
                    )
                )
                {
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
                }
            }
            else if (!_currentUser.TenantId.HasValue || _currentUser.TenantId.Value != tenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
            }
        }

        var domain = await _domainRepo.GetByIdAsync(domainId, ct: ct);
        if (domain == null || domain.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("domain"));

        var owningTenant = _tenantRepository is null
            ? null
            : await _tenantRepository.GetByIdAsync(tenantId, ct);
        var isInternalTenant = owningTenant?.IsInternal == true;

        if (isInternalTenant && (domain.Type == "auto" || domain.IsPrimary))
            return Error.Forbidden(ErrorCodes.Forbidden, _l["tenant.internalDomainProtected"]);

        // Prevent removing auto-generated domains
        if (domain.Type == "auto")
            return Error.Validation(ErrorCodes.ValidationFailed, _l["domain.cannotRemoveAuto"]);

        if (domain.IsPrimary)
        {
            domain.IsPrimary = false;
            var tenantDomains = await _domainRepo.GetByTenantIdAsync(tenantId, ct);
            var fallbackAuto = tenantDomains.FirstOrDefault(d =>
                d.Id != domain.Id
                && !d.IsDeleted
                && d.IsActive
                && string.Equals(d.Type, "auto", StringComparison.OrdinalIgnoreCase)
            );
            if (fallbackAuto is not null)
            {
                var trackedAuto = await _domainRepo.GetByIdAsync(fallbackAuto.Id, ct: ct);
                if (trackedAuto is not null)
                {
                    trackedAuto.IsPrimary = true;
                    _domainRepo.Update(trackedAuto);
                    trackedAuto.AdvanceRowVersion();
                }
            }
        }

        _domainRepo.Delete(domain);
        await _unitOfWork.SaveChangesAsync(ct); // Persist delete to DB
        if (_verifiedOriginEvaluator is not null)
        {
            await _verifiedOriginEvaluator.EvictDomainAsync(domain.Domain, ct);
        }
        return Result.Success();
    }
}
