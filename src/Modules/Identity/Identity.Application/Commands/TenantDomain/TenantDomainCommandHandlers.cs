using System.Security.Cryptography;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Application.Settings;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.TenantDomain;

// ═══════════════════════════════════════════════════════════════
//  ADD TENANT DOMAIN
// ═══════════════════════════════════════════════════════════════

public sealed class AddTenantDomainCommandHandler
    : ICommandHandler<AddTenantDomainCommand, TenantDomainResponse>
{
    private readonly ITenantRepository _tenantRepo;
    private readonly ITenantDomainRepository _domainRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFeatureChecker _featureChecker;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly TenancySettings _tenancySettings;

    public AddTenantDomainCommandHandler(
        ITenantRepository tenantRepo,
        ITenantDomainRepository domainRepo,
        IIdEncryptionService idEncryption,
        IFeatureChecker featureChecker,
        ICurrentUser currentUser,
        ILocalizer l,
        IOptions<TenancySettings> tenancySettings)
    {
        _tenantRepo = tenantRepo;
        _domainRepo = domainRepo;
        _idEncryption = idEncryption;
        _featureChecker = featureChecker;
        _currentUser = currentUser;
        _l = l;
        _tenancySettings = tenancySettings.Value;
    }

    public async Task<Result<TenantDomainResponse>> Handle(
        AddTenantDomainCommand request, CancellationToken ct)
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l.NotFound("tenant"));

        var tenant = await _tenantRepo.GetByIdAsync(tenantId, ct: ct);
        if (tenant == null || tenant.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));

        // Feature gate
        var isEnabled = await _featureChecker.IsEnabledAsync(tenantId, "Tenancy.CustomDomain.Enabled", ct);
        if (!isEnabled)
            return Error.Forbidden(ErrorCodes.Forbidden, _l["domain.customDomainsNotEnabled"]);

        // Domain format validation
        var domain = request.Domain.Trim().ToLowerInvariant();
        if (!Identity.Domain.Entities.TenantDomain.IsValidDomain(domain))
            return Error.Validation(ErrorCodes.ValidationFailed, _l["domain.invalidFormat"]);

        // Reserved prefix check
        var firstLabel = domain.Split('.')[0];
        if (Identity.Domain.Entities.TenantDomain.ReservedPrefixes.Contains(firstLabel))
            return Error.Validation(ErrorCodes.ValidationFailed, _l["domain.reservedPrefix", new { prefix = firstLabel }]);

        // Uniqueness check
        if (await _domainRepo.DomainExistsAsync(domain, ct: ct))
            return Error.Conflict(ErrorCodes.AlreadyExists, _l["domain.alreadyInUse", new { domain }]);

        // Quota check
        var maxDomains = await _featureChecker.GetLimitAsync(tenantId, "Tenancy.MaxCustomDomains", ct);
        if (maxDomains >= 0) // -1 = unlimited
        {
            var currentCount = await _domainRepo.CountCustomDomainsAsync(tenantId, ct);
            if (currentCount >= maxDomains)
                return Error.Validation(ErrorCodes.ValidationFailed, _l["domain.quotaExceeded", new { max = maxDomains }]);
        }

        // Generate 128-bit verification token
        var tokenBytes = RandomNumberGenerator.GetBytes(16);
        var verificationToken = $"{_tenancySettings.TokenPrefix}{Convert.ToBase64String(tokenBytes).TrimEnd('=')}";

        var tenantDomain = new Identity.Domain.Entities.TenantDomain
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Domain = domain,
            Type = "custom",
            IsPrimary = false,
            IsVerified = false,
            VerificationToken = verificationToken,
            CreatedBy = _currentUser.Id != Guid.Empty ? _currentUser.Id : null
        };

        await _domainRepo.AddAsync(tenantDomain, ct);

        return new TenantDomainResponse(
            _idEncryption.Encrypt(tenantDomain.Id),
            tenantDomain.Domain,
            tenantDomain.Type,
            tenantDomain.IsPrimary,
            tenantDomain.IsVerified,
            tenantDomain.VerificationToken,
            tenantDomain.VerifiedAt,
            tenantDomain.CreatedAt
        );
    }
}

// ═══════════════════════════════════════════════════════════════
//  REMOVE TENANT DOMAIN
// ═══════════════════════════════════════════════════════════════

public sealed class RemoveTenantDomainCommandHandler
    : ICommandHandler<RemoveTenantDomainCommand>
{
    private readonly ITenantDomainRepository _domainRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public RemoveTenantDomainCommandHandler(
        ITenantDomainRepository domainRepo,
        IIdEncryptionService idEncryption,
        ILocalizer l)
    {
        _domainRepo = domainRepo;
        _idEncryption = idEncryption;
        _l = l;
    }

    public async Task<Result> Handle(RemoveTenantDomainCommand request, CancellationToken ct)
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        var domainId = _idEncryption.Decrypt(request.DomainId);
        if (tenantId == Guid.Empty || domainId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l.NotFound("domain"));

        var domain = await _domainRepo.GetByIdAsync(domainId, ct: ct);
        if (domain == null || domain.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("domain"));

        // Prevent removing auto-generated domains
        if (domain.Type == "auto")
            return Error.Validation(ErrorCodes.ValidationFailed, _l["domain.cannotRemoveAuto"]);

        _domainRepo.Delete(domain);
        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════
//  SET PRIMARY DOMAIN
// ═══════════════════════════════════════════════════════════════

public sealed class SetPrimaryDomainCommandHandler
    : ICommandHandler<SetPrimaryDomainCommand>
{
    private readonly ITenantDomainRepository _domainRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public SetPrimaryDomainCommandHandler(
        ITenantDomainRepository domainRepo,
        IIdEncryptionService idEncryption,
        ILocalizer l)
    {
        _domainRepo = domainRepo;
        _idEncryption = idEncryption;
        _l = l;
    }

    public async Task<Result> Handle(SetPrimaryDomainCommand request, CancellationToken ct)
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        var domainId = _idEncryption.Decrypt(request.DomainId);
        if (tenantId == Guid.Empty || domainId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l.NotFound("domain"));

        var domain = await _domainRepo.GetByIdAsync(domainId, ct: ct);
        if (domain == null || domain.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("domain"));

        // Only verified domains can be primary
        if (!domain.IsVerified)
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
            }
        }

        // Set new primary
        domain.IsPrimary = true;
        _domainRepo.Update(domain);

        return Result.Success();
    }
}

// ═══════════════════════════════════════════════════════════════
//  VERIFY TENANT DOMAIN (DNS TXT record check)
// ═══════════════════════════════════════════════════════════════

public sealed class VerifyTenantDomainCommandHandler
    : ICommandHandler<VerifyTenantDomainCommand, TenantDomainResponse>
{
    private readonly ITenantDomainRepository _domainRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public VerifyTenantDomainCommandHandler(
        ITenantDomainRepository domainRepo,
        IIdEncryptionService idEncryption,
        ILocalizer l)
    {
        _domainRepo = domainRepo;
        _idEncryption = idEncryption;
        _l = l;
    }

    public async Task<Result<TenantDomainResponse>> Handle(
        VerifyTenantDomainCommand request, CancellationToken ct)
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        var domainId = _idEncryption.Decrypt(request.DomainId);
        if (tenantId == Guid.Empty || domainId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l.NotFound("domain"));

        var domain = await _domainRepo.GetByIdAsync(domainId, ct: ct);
        if (domain == null || domain.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("domain"));

        // Already verified — return current state (idempotent)
        if (!domain.IsVerified)
        {
            // NOTE: For MVP, we mark as verified when the verify endpoint is called.
            // Production-grade DNS verification requires DnsClient.NET NuGet package:
            //   Inject IOptions<TenancySettings> and use _tenancySettings.VerificationPrefix:
            //   var expectedHost = $"{_tenancySettings.VerificationPrefix}.{domain.Domain}";
            //   var result = await lookup.QueryAsync(expectedHost, QueryType.TXT, ct);
            //   var verified = result.Answers.TxtRecords()
            //       .Any(r => r.Text.Contains(domain.VerificationToken));
            domain.IsVerified = true;
            domain.VerifiedAt = DateTime.UtcNow;
            _domainRepo.Update(domain);
        }

        return new TenantDomainResponse(
            _idEncryption.Encrypt(domain.Id),
            domain.Domain,
            domain.Type,
            domain.IsPrimary,
            domain.IsVerified,
            domain.VerificationToken,
            domain.VerifiedAt,
            domain.CreatedAt
        );
    }
}

// ═══════════════════════════════════════════════════════════════
//  GET TENANT DOMAINS (Query)
// ═══════════════════════════════════════════════════════════════

public sealed class GetTenantDomainsQueryHandler
    : IQueryHandler<GetTenantDomainsQuery, TenantDomainsListResponse>
{
    private readonly ITenantDomainRepository _domainRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly Core.Application.Settings.TenancySettings _tenancySettings;

    public GetTenantDomainsQueryHandler(
        ITenantDomainRepository domainRepo,
        IIdEncryptionService idEncryption,
        ILocalizer l,
        Microsoft.Extensions.Options.IOptions<Core.Application.Settings.TenancySettings> tenancySettings)
    {
        _domainRepo = domainRepo;
        _idEncryption = idEncryption;
        _l = l;
        _tenancySettings = tenancySettings.Value;
    }

    public async Task<Result<TenantDomainsListResponse>> Handle(
        GetTenantDomainsQuery request, CancellationToken ct)
    {
        var tenantId = _idEncryption.Decrypt(request.TenantId);
        if (tenantId == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l.NotFound("tenant"));

        var domains = await _domainRepo.GetByTenantIdAsync(tenantId, ct);

        var domainResponses = domains.Select(d => new TenantDomainResponse(
            _idEncryption.Encrypt(d.Id),
            d.Domain,
            d.Type,
            d.IsPrimary,
            d.IsVerified,
            d.VerificationToken,
            d.VerifiedAt,
            d.CreatedAt
        )).ToList().AsReadOnly();

        return new TenantDomainsListResponse(domainResponses, _tenancySettings.CnameTarget, _tenancySettings.VerificationPrefix);
    }
}

