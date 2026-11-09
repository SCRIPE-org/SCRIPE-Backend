using System.Security.Cryptography;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.TenantDomain;

// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  ADD TENANT DOMAIN
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Executes the business operations for processing the <see cref="AddTenantDomain"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class AddTenantDomainCommandHandler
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

    public AddTenantDomainCommandHandler(
        ITenantRepository tenantRepo,
        ITenantDomainRepository domainRepo,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IFeatureChecker featureChecker,
        ICurrentUser currentUser,
        ILocalizer l,
        IOptions<TenancySettings> tenancySettings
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
    }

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

        // Domain input normalization (strip protocol, trailing slash/path, trailing dots)
        var domain = request.Domain.Trim().ToLowerInvariant();
        if (domain.StartsWith("https://"))
            domain = domain["https://".Length..];
        else if (domain.StartsWith("http://"))
            domain = domain["http://".Length..];

        var slashIndex = domain.IndexOf('/');
        if (slashIndex >= 0)
            domain = domain[..slashIndex];

        domain = domain.Trim().TrimEnd('.');

        // Domain format validation
        if (!Identity.Domain.Entities.TenantDomain.IsValidDomain(domain))
            return Error.Validation(ErrorCodes.ValidationFailed, _l["domain.invalidFormat"]);

        // Platform domain guard: custom domains cannot be or end with the platform domain
        var platformDomain = _tenancySettings.PlatformDomain?.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(platformDomain))
        {
            if (
                domain.Equals(platformDomain, StringComparison.OrdinalIgnoreCase)
                || domain.EndsWith($".{platformDomain}", StringComparison.OrdinalIgnoreCase)
            )
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["domain.platformDomainNotAllowed"]
                );
            }
        }

        // Uniqueness and soft-delete existence check
        if (await _domainRepo.DomainExistsAsync(domain, ct: ct))
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["domain.alreadyInUse", new { domain }]
            );

        var existingDomain = await _domainRepo.GetAnyByDomainAsync(domain, ct: ct);
        if (existingDomain != null && !existingDomain.IsDeleted)
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["domain.alreadyInUse", new { domain }]
            );

        // Redirect validation and normalization
        string? normalizedRedirectTo = null;
        int? redirectStatusCode = null;

        if (!string.IsNullOrWhiteSpace(request.RedirectTo))
        {
            var redirectTo = request.RedirectTo.Trim().ToLowerInvariant();
            if (redirectTo.StartsWith("https://"))
                redirectTo = redirectTo["https://".Length..];
            else if (redirectTo.StartsWith("http://"))
                redirectTo = redirectTo["http://".Length..];

            var rSlashIndex = redirectTo.IndexOf('/');
            if (rSlashIndex >= 0)
                redirectTo = redirectTo[..rSlashIndex];

            redirectTo = redirectTo.Trim().TrimEnd('.');

            if (redirectTo.Equals(domain, StringComparison.OrdinalIgnoreCase))
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["domain.cannotRedirectToSelf"]
                );

            if (!Identity.Domain.Entities.TenantDomain.IsValidDomain(redirectTo))
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["domain.invalidRedirectDomain"]
                );

            // Circular redirect guard: check if the target domain exists and already redirects back to this domain
            var existingTarget = await _domainRepo.GetByDomainAsync(redirectTo, ct: ct);
            if (
                existingTarget != null
                && !string.IsNullOrWhiteSpace(existingTarget.RedirectTo)
                && existingTarget.RedirectTo.Equals(domain, StringComparison.OrdinalIgnoreCase)
            )
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["domain.circularRedirectDetected"]
                );
            }

            normalizedRedirectTo = redirectTo;
            redirectStatusCode =
                request.RedirectStatusCode.HasValue
                && Identity.Domain.Entities.TenantDomain.IsValidRedirectStatusCode(
                    request.RedirectStatusCode
                )
                    ? request.RedirectStatusCode.Value
                    : 308; // Default to 308 Permanent Redirect
        }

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
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException)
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
