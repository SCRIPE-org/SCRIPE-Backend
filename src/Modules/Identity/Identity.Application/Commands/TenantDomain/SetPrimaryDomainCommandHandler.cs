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
//  SET PRIMARY DOMAIN
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Executes the business operations for processing the <see cref="SetPrimaryDomainCommand"/>.
/// Integrates with atomic database tracking changes, ID parameter decryption checks, and localized response codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class SetPrimaryDomainCommandHandler
    : IRequestHandler<SetPrimaryDomainCommand, Result>
{
    private readonly ITenantDomainRepository _domainRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly ICurrentUser? _currentUser;
    private readonly IDataScopeService? _dataScopeService;
    private readonly IVerifiedOriginEvaluator? _verifiedOriginEvaluator;

    /// <summary>
    /// Initializes a new instance of <see cref="SetPrimaryDomainCommandHandler"/>.
    /// </summary>
    public SetPrimaryDomainCommandHandler(
        ITenantDomainRepository domainRepo,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ILocalizer l,
        ICurrentUser? currentUser = null,
        IDataScopeService? dataScopeService = null,
        IVerifiedOriginEvaluator? verifiedOriginEvaluator = null
    )
    {
        _domainRepo = domainRepo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _l = l;
        _currentUser = currentUser;
        _dataScopeService = dataScopeService;
        _verifiedOriginEvaluator = verifiedOriginEvaluator;
    }

    /// <summary>
    /// Marks a verified tenant domain as the primary domain for the tenant.
    /// </summary>
    public async Task<Result> Handle(SetPrimaryDomainCommand request, CancellationToken ct)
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

        if (
            request.RowVersion is { Length: > 0 }
            && domain.RowVersion is { Length: > 0 }
            && !domain.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The domain record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        // Only active, verified domains can be primary
        if (!domain.IsVerified || !domain.IsActive)
            return Error.Validation(ErrorCodes.ValidationFailed, _l["domain.onlyVerifiedPrimary"]);

        // Unset current primary
        var allDomains = await _domainRepo.GetByTenantIdAsync(tenantId, ct);
        foreach (var d in allDomains.Where(d => d.IsPrimary && d.Id != domainId))
        {
            var tracked = await _domainRepo.GetByIdAsync(d.Id, ct: ct);
            if (tracked != null)
            {
                tracked.IsPrimary = false;
                _domainRepo.Update(tracked);
                tracked.AdvanceRowVersion();
            }
        }

        // Set new primary
        domain.IsPrimary = true;
        _domainRepo.Update(domain);
        domain.AdvanceRowVersion();
        try
        {
            await _unitOfWork.SaveChangesAsync(ct); // Persist all primary flag changes to DB
            if (_verifiedOriginEvaluator is not null)
            {
                await _verifiedOriginEvaluator.EvictDomainAsync(domain.Domain, ct);
            }
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The domain record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        return Result.Success();
    }
}
