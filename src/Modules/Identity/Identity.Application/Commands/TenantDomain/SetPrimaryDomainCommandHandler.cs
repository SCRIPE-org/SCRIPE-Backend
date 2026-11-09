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
//  SET PRIMARY DOMAIN
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Executes the business operations for processing the <see cref="SetPrimaryDomain"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class SetPrimaryDomainCommandHandler
    : IRequestHandler<SetPrimaryDomainCommand, Result>
{
    private readonly ITenantDomainRepository _domainRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public SetPrimaryDomainCommandHandler(
        ITenantDomainRepository domainRepo,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ILocalizer l
    )
    {
        _domainRepo = domainRepo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _l = l;
    }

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
        await _unitOfWork.SaveChangesAsync(ct); // Persist all primary flag changes to DB

        return Result.Success();
    }
}
