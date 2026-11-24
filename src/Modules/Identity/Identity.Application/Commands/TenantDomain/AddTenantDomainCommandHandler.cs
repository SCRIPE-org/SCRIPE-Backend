using System.Security.Cryptography;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.TenantDomain;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  ADD TENANT DOMAIN
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Executes the business operations for processing the <see cref="AddTenantDomainCommand"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed partial class AddTenantDomainCommandHandler
    : IRequestHandler<AddTenantDomainCommand, Result<TenantDomainResponse>>
{
    private readonly ITenantRepository _tenantRepo;
    private readonly ITenantDomainRepository _domainRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFeatureChecker _featureChecker;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly TenancySettings _tenancySettings;
    private readonly IVerifiedOriginEvaluator? _verifiedOriginEvaluator;
    private readonly IConfiguration? _configuration;

    /// <summary>
    /// Initializes a new instance of the <see cref="AddTenantDomainCommandHandler"/> class.
    /// </summary>
    public AddTenantDomainCommandHandler(
        ITenantRepository tenantRepo,
        ITenantDomainRepository domainRepo,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IFeatureChecker featureChecker,
        ICurrentUser currentUser,
        ILocalizer l,
        IOptions<TenancySettings> tenancySettings,
        IVerifiedOriginEvaluator? verifiedOriginEvaluator = null,
        IConfiguration? configuration = null
    )
    {
        _tenantRepo = tenantRepo;
        _domainRepo = domainRepo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _featureChecker = featureChecker;
        _currentUser = currentUser;
        _l = l;
        _tenancySettings = tenancySettings.Value;
        _verifiedOriginEvaluator = verifiedOriginEvaluator;
        _configuration = configuration;
    }

    /// <summary>
    /// Validates custom domain ownership rules and adds or reclaims a tenant domain mapping.
    /// </summary>
    public async Task<Result<TenantDomainResponse>> Handle(
        AddTenantDomainCommand request,
        CancellationToken ct
    )
    {
        var tenantIdDecrypted = _idEncryption.TryDecrypt(request.TenantId);
        if (tenantIdDecrypted is null || tenantIdDecrypted == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l.NotFound("tenant"));
        var tenantId = tenantIdDecrypted.Value;

        // Tenant has no TenantId property, so it is never filtered by the ambient tenant
        // filter regardless of the fetch below — without this explicit check, any admin
        // holding the ordinary tenants.update permission could add a custom domain to ANY
        // OTHER tenant by changing the route id. See
        // SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-11.
        if (_currentUser.TenantId.HasValue)
        {
            if (tenantId != _currentUser.TenantId)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }
        else if (!_currentUser.IsSystemProtectedAdmin)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        var tenant = await _tenantRepo.GetByIdAsync(tenantId, ct: ct);
        if (tenant == null || tenant.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));

        // Feature gate
        var isEnabled = await _featureChecker.IsEnabledAsync(
            tenantId,
            "Tenancy.CustomDomain.Enabled",
            ct
        );
        if (!isEnabled)
            return Error.Forbidden(ErrorCodes.Forbidden, _l["domain.customDomainsNotEnabled"]);

        var domainResult = await ValidateDomainAsync(request.Domain, ct);
        if (domainResult.IsFailure)
            return domainResult.Error;

        var (domain, existingDomain) = domainResult.Value;

        var redirectResult = await ValidateRedirectAsync(
            request.RedirectTo,
            request.RedirectStatusCode,
            domain,
            tenantId,
            ct
        );
        if (redirectResult.IsFailure)
            return redirectResult.Error;

        var (normalizedRedirectTo, redirectStatusCode) = redirectResult.Value;

        // Quota check
        var maxDomains = await _featureChecker.GetLimitAsync(
            tenantId,
            "Tenancy.MaxCustomDomains",
            ct
        );
        if (maxDomains >= 0) // -1 = unlimited
        {
            var currentCount = await _domainRepo.CountCustomDomainsAsync(tenantId, ct);
            if (currentCount >= maxDomains)
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["domain.quotaExceeded", new { max = maxDomains }]
                );
        }

        // Generate 128-bit verification token
        var tokenBytes = RandomNumberGenerator.GetBytes(16);
        var verificationToken =
            $"{_tenancySettings.TokenPrefix}{Convert.ToBase64String(tokenBytes).TrimEnd('=')}";

        Identity.Domain.Entities.TenantDomain targetDomain;

        if (existingDomain != null && existingDomain.IsDeleted)
        {
            // Resurrect / reclaim soft-deleted domain (same tenant re-adding or reclaimed per GAP-M6)
            existingDomain.TenantId = tenantId;
            existingDomain.Domain = domain;
            existingDomain.Type = "custom";
            existingDomain.IsPrimary = false;
            existingDomain.IsVerified = false;
            existingDomain.IsActive = true;
            existingDomain.VerifiedAt = null;
            existingDomain.VerificationToken = verificationToken;
            existingDomain.CreatedBy = _currentUser.Id != Guid.Empty ? _currentUser.Id : null;
            existingDomain.CreatedAt = DateTime.UtcNow;
            existingDomain.ModifiedBy = null;
            existingDomain.ModifiedAt = null;
            existingDomain.IsDeleted = false;
            existingDomain.DeletedAt = null;
            existingDomain.DeletedBy = null;
            existingDomain.RedirectTo = normalizedRedirectTo;
            existingDomain.RedirectStatusCode = redirectStatusCode;

            _domainRepo.Update(existingDomain);
            targetDomain = existingDomain;
        }
        else
        {
            targetDomain = new Identity.Domain.Entities.TenantDomain
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Domain = domain,
                Type = "custom",
                IsPrimary = false,
                IsVerified = false,
                VerificationToken = verificationToken,
                CreatedBy = _currentUser.Id != Guid.Empty ? _currentUser.Id : null,
                RedirectTo = normalizedRedirectTo,
                RedirectStatusCode = redirectStatusCode,
            };

            await _domainRepo.AddAsync(targetDomain, ct);
        }

        try
        {
            await _unitOfWork.SaveChangesAsync(ct); // Persist changes to DB
            if (_verifiedOriginEvaluator is not null)
            {
                await _verifiedOriginEvaluator.EvictDomainAsync(targetDomain.Domain, ct);
            }
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateException")
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["domain.alreadyInUse", new { domain }]
            );
        }

        return new TenantDomainResponse(
            _idEncryption.Encrypt(targetDomain.Id),
            targetDomain.Domain,
            targetDomain.Type,
            targetDomain.IsPrimary,
            targetDomain.IsVerified,
            targetDomain.VerificationToken,
            targetDomain.VerifiedAt,
            targetDomain.CreatedAt,
            targetDomain.RedirectTo,
            targetDomain.RedirectStatusCode
        );
    }
}
