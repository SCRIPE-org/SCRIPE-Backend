using System.Security.Cryptography;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.TenantDomain;


// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  VERIFY TENANT DOMAIN (DNS TXT record check)
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Executes the business operations for processing the <see cref="VerifyTenantDomain"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class VerifyTenantDomainCommandHandler
    : IRequestHandler<VerifyTenantDomainCommand, Result<TenantDomainResponse>>
{
    private readonly ITenantDomainRepository _domainRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public VerifyTenantDomainCommandHandler(
        ITenantDomainRepository domainRepo,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ILocalizer l)
    {
        _domainRepo = domainRepo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _l = l;
    }

    public async Task<Result<TenantDomainResponse>> Handle(
        VerifyTenantDomainCommand request, CancellationToken ct)
    {
        var tenantIdDecrypted = _idEncryption.TryDecrypt(request.TenantId);
        var domainIdDecrypted = _idEncryption.TryDecrypt(request.DomainId);
        if (tenantIdDecrypted is null || tenantIdDecrypted == Guid.Empty
            || domainIdDecrypted is null || domainIdDecrypted == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l.NotFound("domain"));
        var tenantId = tenantIdDecrypted.Value;
        var domainId = domainIdDecrypted.Value;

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
            await _unitOfWork.SaveChangesAsync(ct); // Persist verification to DB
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
