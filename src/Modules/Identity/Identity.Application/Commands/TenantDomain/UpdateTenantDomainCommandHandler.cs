using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.TenantDomain;

/// <summary>
/// Executes the business operations for updating a tenant domain's configuration (e.g., redirect settings).
/// </summary>
public sealed class UpdateTenantDomainCommandHandler
    : IRequestHandler<UpdateTenantDomainCommand, Result<TenantDomainResponse>>
{
    private readonly ITenantDomainRepository _domainRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IVerifiedOriginEvaluator? _verifiedOriginEvaluator;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateTenantDomainCommandHandler"/>.
    /// </summary>
    public UpdateTenantDomainCommandHandler(
        ITenantDomainRepository domainRepo,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer l,
        IVerifiedOriginEvaluator? verifiedOriginEvaluator = null
    )
    {
        _domainRepo = domainRepo;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = l;
        _verifiedOriginEvaluator = verifiedOriginEvaluator;
    }

    /// <summary>
    /// Updates configuration (such as redirect settings) for an existing tenant domain.
    /// </summary>
    public async Task<Result<TenantDomainResponse>> Handle(
        UpdateTenantDomainCommand request,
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
        {
            return Error.NotFound(ErrorCodes.InvalidId, _l.NotFound("domain"));
        }
        var tenantId = tenantIdDecrypted.Value;
        var domainId = domainIdDecrypted.Value;

        if (_currentUser.TenantId.HasValue)
        {
            if (tenantId != _currentUser.TenantId)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }
        else if (!_currentUser.IsSystemProtectedAdmin)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        var domain = await _domainRepo.GetByIdAsync(domainId, ct: ct);
        if (domain == null || domain.TenantId != tenantId)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("domain"));

        if (
            domain.RowVersion is { Length: > 0 }
            && (
                request.RowVersion is not { Length: > 0 }
                || !domain.RowVersion.SequenceEqual(request.RowVersion)
            )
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

        if (domain.Type == "auto")
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["domain.autoDomainCannotRedirect"]
            );

        // Normalize and validate redirect target if provided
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

            if (redirectTo.Equals(domain.Domain, StringComparison.OrdinalIgnoreCase))
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["domain.cannotRedirectToSelf"]
                );

            if (!Identity.Domain.Entities.TenantDomain.IsValidDomain(redirectTo))
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["domain.invalidRedirectDomain"]
                );

            // Same-tenant ownership guard (prevents open and cross-tenant phishing redirects)
            var existingTarget = await _domainRepo.GetByDomainAsync(redirectTo, ct: ct);
            if (
                existingTarget is null
                || existingTarget.IsDeleted
                || !existingTarget.IsActive
                || existingTarget.TenantId != tenantId
            )
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["domain.invalidRedirectDomain"]
                );
            }

            // Circular redirect guard
            if (
                !string.IsNullOrWhiteSpace(existingTarget.RedirectTo)
                && existingTarget.RedirectTo.Equals(
                    domain.Domain,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["domain.circularRedirectDetected"]
                );
            }

            domain.RedirectTo = redirectTo;
            domain.RedirectStatusCode =
                request.RedirectStatusCode.HasValue
                && Identity.Domain.Entities.TenantDomain.IsValidRedirectStatusCode(
                    request.RedirectStatusCode
                )
                    ? request.RedirectStatusCode.Value
                    : 308;
        }
        else
        {
            // Clear redirect configuration (direct environment connection)
            domain.RedirectTo = null;
            domain.RedirectStatusCode = null;
        }

        _domainRepo.Update(domain);
        domain.AdvanceRowVersion();
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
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
