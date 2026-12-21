using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for <see cref="AuthenticateExternalSamlUserCommand"/>.
/// </summary>
/// <remarks>
/// The assertion signature and the single-use state ticket are verified by <see cref="ISamlClientService"/> before this runs.
/// Security rules enforced here:
/// <list type="bullet">
/// <item>The <see cref="Identity.Domain.Entities.ExternalLogin"/> is resolved FIRST by
/// <c>(IdentityProviderId, ProviderKey)</c> (with a tenant-scoped legacy fallback for pre-migration rows); an account that
/// already has a login for this provider with a different NameID is rejected (blocks subject-swap takeover).</item>
/// <item>E-mail auto-linking is tenant-scoped (<c>IAdminRepository.GetByEmailAsync(email, tenantId)</c>) and never sets both
/// <c>AdminId</c> and <c>UserId</c>.</item>
/// <item>Admin lockout, suspension, deactivation, hybrid IdP MFA trust and set-based <c>LastLoginAt</c> updates delegate to
/// the shared <see cref="IExternalAdminSessionService"/> so SAML and OIDC security rules never drift.</item>
/// <item><see cref="ExternalAuthPurposes.Link"/> attaches the identity to the admin recorded in the server-side ticket and
/// issues no tokens.</item>
/// </list>
/// </remarks>
public sealed partial class AuthenticateExternalSamlUserCommandHandler
    : IRequestHandler<AuthenticateExternalSamlUserCommand, Result<SamlAuthResult>>
{
    private const string TwoFactorSource = "saml";

    private readonly IExternalLoginRepository _externalLoginRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly IExternalAdminSessionService _adminSessionService;
    private readonly ITwoFactorPendingTicketService _twoFactorTickets;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdentityProviderRepository _idpRepository;
    private readonly ILocalizer _l;
    private readonly ISessionIssuerService? _sessionIssuerService;
    private readonly IAuditService? _auditService;
    private readonly ITenantDomainRepository? _tenantDomainRepository;
    private readonly ICacheService? _cache;
    private readonly IIdEncryptionService? _idEncryption;
    private readonly ITenantRepository? _tenantRepository;

    /// <summary>
    /// Initializes a new instance of the <see cref="AuthenticateExternalSamlUserCommandHandler"/> class.
    /// </summary>
    public AuthenticateExternalSamlUserCommandHandler(
        IExternalLoginRepository externalLoginRepository,
        IAdminRepository adminRepository,
        ICustomerAccountRepository customerAccountRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        IExternalAdminSessionService adminSessionService,
        ITwoFactorPendingTicketService twoFactorTickets,
        IIdentityUnitOfWork unitOfWork,
        IIdentityProviderRepository idpRepository,
        ILocalizer localizer,
        ISessionIssuerService? sessionIssuerService = null,
        IAuditService? auditService = null,
        ITenantDomainRepository? tenantDomainRepository = null,
        ICacheService? cache = null,
        IIdEncryptionService? idEncryption = null,
        ITenantRepository? tenantRepository = null
    )
    {
        _externalLoginRepository = externalLoginRepository;
        _adminRepository = adminRepository;
        _customerAccountRepository = customerAccountRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _adminSessionService = adminSessionService;
        _twoFactorTickets = twoFactorTickets;
        _unitOfWork = unitOfWork;
        _idpRepository = idpRepository;
        _l = localizer;
        _sessionIssuerService = sessionIssuerService;
        _auditService = auditService;
        _tenantDomainRepository = tenantDomainRepository;
        _cache = cache;
        _idEncryption = idEncryption;
        _tenantRepository = tenantRepository;
    }

    /// <summary>
    /// Handles the authenticate external SAML user operation (login or sudo-gated link).
    /// </summary>
    public async Task<Result<SamlAuthResult>> Handle(
        AuthenticateExternalSamlUserCommand request,
        CancellationToken ct
    )
    {
        var provider = await _idpRepository.GetByIdAsync(request.ProviderId, ct);
        if (provider is null || !provider.IsActive)
        {
            return Result.Failure<SamlAuthResult>(
                Error.NotFound(ErrorCodes.NotFound, _l.NotFound("provider"))
            );
        }

        var email = NormalizeEmail(request.Email);

        if (string.Equals(request.Purpose, ExternalAuthPurposes.Link, StringComparison.Ordinal))
            return await LinkAsync(provider, request, email, ct);

        if (!provider.EnabledForAdmins && !provider.EnabledForCustomerAccounts)
        {
            return Result.Failure<SamlAuthResult>(
                Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
            );
        }

        if (
            provider.TenantId.HasValue
            && request.TargetTenantId.HasValue
            && request.TargetTenantId.Value != provider.TenantId.Value
        )
        {
            return Result.Failure<SamlAuthResult>(
                Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
            );
        }

        // 1. Resolve the ExternalLogin FIRST by (IdentityProviderId, ProviderKey == NameID).
        var matchedLogin = await FindExistingLoginAsync(provider, request.Subject, ct);
        if (matchedLogin is { AdminId: not null, CustomerAccountId: not null })
        {
            return Result.Failure<SamlAuthResult>(
                Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["sso.invalidExternalLogin"])
            );
        }

        Guid? adminId = matchedLogin?.AdminId;
        Guid? userId = matchedLogin?.CustomerAccountId;
        var needsLink = false;

        if (provider.TenantId is null)
        {
            if (matchedLogin is null && email is null)
                return NoLinkedAccount();

            var globalResolution = await ResolveGlobalSamlAsync(
                provider,
                request,
                email ?? string.Empty,
                matchedLogin,
                ct
            );
            if (globalResolution.ImmediateResult is not null)
                return globalResolution.ImmediateResult;

            if (globalResolution.Handled)
            {
                adminId = globalResolution.AdminId;
                matchedLogin = globalResolution.MatchedLogin;
                needsLink = globalResolution.NeedsLink;
            }
        }

        // 2. Signature-validated, tenant-scoped e-mail auto-link when no subject link exists yet.
        if (matchedLogin is null && !adminId.HasValue)
        {
            if (email is null)
                return NoLinkedAccount();

            var existingAdmin =
                provider.EnabledForAdmins && provider.TenantId.HasValue
                    ? await _adminRepository.GetByEmailAsync(email, provider.TenantId, ct)
                    : null;
            if (existingAdmin is not null)
            {
                var existingForAdmin = await FindAdminLoginAsync(existingAdmin.Id, provider, ct);
                if (
                    existingForAdmin is not null
                    && !string.Equals(
                        existingForAdmin.ProviderKey,
                        request.Subject,
                        StringComparison.Ordinal
                    )
                )
                {
                    // Account already bound to a different external subject: block subject-swap takeover.
                    return Result.Failure<SamlAuthResult>(
                        Error.Unauthorized("SSO_SUBJECT_MISMATCH", _l["sso.subjectMismatch"])
                    );
                }

                adminId = existingAdmin.Id;
                needsLink = existingForAdmin is null;
                matchedLogin = existingForAdmin;
            }
            else if (provider.EnabledForCustomerAccounts)
            {
                var (existingUser, userLookupError) =
                    await ExternalProviderTenantPolicy.ResolveCustomerAccountForAutoLinkAsync(
                        _customerAccountRepository,
                        _tenantRepository,
                        email,
                        provider.TenantId,
                        request.TargetTenantId,
                        _l["auth.forbidden"],
                        ct,
                        provider.Slug,
                        _idpRepository
                    );
                if (userLookupError is not null)
                    return Result.Failure<SamlAuthResult>(userLookupError);
                if (existingUser is null)
                    return NoLinkedAccount();

                var existingForUser = await FindCustomerAccountLoginAsync(
                    existingUser.Id,
                    provider,
                    ct
                );
                if (
                    existingForUser is not null
                    && !string.Equals(
                        existingForUser.ProviderKey,
                        request.Subject,
                        StringComparison.Ordinal
                    )
                )
                {
                    return Result.Failure<SamlAuthResult>(
                        Error.Unauthorized("SSO_SUBJECT_MISMATCH", _l["sso.subjectMismatch"])
                    );
                }

                userId = existingUser.Id;
                needsLink = existingForUser is null;
                matchedLogin = existingForUser;
            }
            else
            {
                return NoLinkedAccount();
            }
        }

        return await CompleteResolvedSamlPrincipalAsync(
            provider,
            request,
            email,
            adminId,
            userId,
            matchedLogin,
            needsLink,
            ct
        );
    }
}
