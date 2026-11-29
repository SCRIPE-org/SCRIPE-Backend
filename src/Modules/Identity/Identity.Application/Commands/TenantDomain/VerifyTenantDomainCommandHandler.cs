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
//  VERIFY TENANT DOMAIN (DNS TXT record check)
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Executes the business operations for processing the <see cref="VerifyTenantDomainCommand"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class VerifyTenantDomainCommandHandler
    : IRequestHandler<VerifyTenantDomainCommand, Result<TenantDomainResponse>>
{
    private readonly ITenantDomainRepository _domainRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDnsVerificationService _dnsVerifier;
    private readonly ILocalizer _l;
    private readonly TenancySettings _tenancySettings;
    private readonly ICurrentUser? _currentUser;
    private readonly IDataScopeService? _dataScopeService;
    private readonly IVerifiedOriginEvaluator? _verifiedOriginEvaluator;

    /// <summary>
    /// Initializes a new instance of the <see cref="VerifyTenantDomainCommandHandler"/> class.
    /// </summary>
    public VerifyTenantDomainCommandHandler(
        ITenantDomainRepository domainRepo,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IDnsVerificationService dnsVerifier,
        ILocalizer l,
        IOptions<TenancySettings> tenancySettings,
        ICurrentUser? currentUser = null,
        IDataScopeService? dataScopeService = null,
        IVerifiedOriginEvaluator? verifiedOriginEvaluator = null
    )
    {
        _domainRepo = domainRepo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _dnsVerifier = dnsVerifier;
        _l = l;
        _tenancySettings = tenancySettings.Value;
        _currentUser = currentUser;
        _dataScopeService = dataScopeService;
        _verifiedOriginEvaluator = verifiedOriginEvaluator;
    }

    /// <summary>
    /// Handles the verify tenant domain operation.
    /// </summary>
    public async Task<Result<TenantDomainResponse>> Handle(
        VerifyTenantDomainCommand request,
        CancellationToken ct
    )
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

        // Auto-generated platform subdomains are system-managed and never subject to public DoH TXT checks.
        if (string.Equals(domain.Type, "auto", StringComparison.OrdinalIgnoreCase))
        {
            return new TenantDomainResponse(
                _idEncryption.Encrypt(domain.Id),
                domain.Domain,
                domain.Type,
                domain.IsPrimary,
                domain.IsVerified,
                domain.VerificationToken,
                domain.VerifiedAt,
                domain.CreatedAt,
                domain.RedirectTo,
                domain.RedirectStatusCode
            );
        }

        if (!domain.IsActive)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Disabled domains cannot be verified."
            );
        }

        // Always execute live DNS TXT ownership verification via public DoH resolvers
        var verificationResult = await _dnsVerifier.VerifyDomainAsync(
            domain.Domain,
            domain.VerificationToken ?? string.Empty,
            _tenancySettings.VerificationPrefix,
            _tenancySettings.CnameTarget,
            ct
        );

        if (verificationResult.IsVerified)
        {
            if (!domain.IsVerified)
            {
                domain.IsVerified = true;
                domain.VerifiedAt = DateTime.UtcNow;
                _domainRepo.Update(domain);
                await _unitOfWork.SaveChangesAsync(ct);
            }
        }
        else
        {
            // DNS records removed or misconfigured — revert verified status (Vercel-grade behavior)
            if (domain.IsVerified)
            {
                domain.IsVerified = false;
                domain.VerifiedAt = null;
                _domainRepo.Update(domain);
                await _unitOfWork.SaveChangesAsync(ct);
            }
        }

        if (_verifiedOriginEvaluator is not null)
        {
            await _verifiedOriginEvaluator.EvictDomainAsync(domain.Domain, ct);
        }

        return new TenantDomainResponse(
            _idEncryption.Encrypt(domain.Id),
            domain.Domain,
            domain.Type,
            domain.IsPrimary,
            domain.IsVerified,
            domain.VerificationToken,
            domain.VerifiedAt,
            domain.CreatedAt,
            domain.RedirectTo,
            domain.RedirectStatusCode
        );
    }
}
