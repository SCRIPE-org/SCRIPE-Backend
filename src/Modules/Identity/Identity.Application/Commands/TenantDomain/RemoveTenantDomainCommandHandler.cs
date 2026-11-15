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

    /// <summary>
    /// Initializes a new instance of the <see cref="RemoveTenantDomainCommandHandler"/> class.
    /// </summary>
    public RemoveTenantDomainCommandHandler(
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

        var domain = await _domainRepo.GetByIdAsync(domainId, ct: ct);
        if (domain == null || domain.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("domain"));

        // Prevent removing auto-generated domains
        if (domain.Type == "auto")
            return Error.Validation(ErrorCodes.ValidationFailed, _l["domain.cannotRemoveAuto"]);

        _domainRepo.Delete(domain);
        await _unitOfWork.SaveChangesAsync(ct); // Persist delete to DB
        return Result.Success();
    }
}
