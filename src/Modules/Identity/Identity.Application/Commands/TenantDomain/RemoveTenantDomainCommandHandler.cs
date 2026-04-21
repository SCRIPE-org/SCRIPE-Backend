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


// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
//  REMOVE TENANT DOMAIN
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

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
