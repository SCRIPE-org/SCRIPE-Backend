using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handles <see cref="RedeemExternalAuthHandoffCommand"/> with atomic single-use claim,
/// constant-time <c>State</c> validation, caller <c>Origin</c> verification on non-continuation
/// login handoffs, deferred <c>purpose == "link"</c> DB commit gated by live caller ownership,
/// live principal and tenant health/revocation re-checks, and sanitized <c>ReturnPath</c>.
/// </summary>
public sealed partial class RedeemExternalAuthHandoffCommandHandler
    : IRequestHandler<RedeemExternalAuthHandoffCommand, Result<ExternalAuthHandoffResultDto>>
{
    private readonly IExternalAuthHandoffStore _handoffStore;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOptions<CentralFederationOptions> _federationOptions;
    private readonly ILocalizer _l;
    private readonly IUserRepository? _adminRepository;
    private readonly ICustomerAccountRepository? _customerAccountRepository;
    private readonly IAccountRevocationCache? _accountRevocationCache;
    private readonly ITenantRepository? _tenantRepository;
    private readonly IExternalLoginRepository? _externalLoginRepository;
    private readonly IIdentityUnitOfWork? _unitOfWork;
    private readonly IDateTimeProvider _clock;

    /// <summary>Initializes a new instance of <see cref="RedeemExternalAuthHandoffCommandHandler"/>.</summary>
    public RedeemExternalAuthHandoffCommandHandler(
        IExternalAuthHandoffStore handoffStore,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IOptions<CentralFederationOptions> federationOptions,
        ILocalizer localizer,
        IUserRepository? adminRepository = null,
        ICustomerAccountRepository? customerAccountRepository = null,
        IAccountRevocationCache? accountRevocationCache = null,
        ITenantRepository? tenantRepository = null,
        IExternalLoginRepository? externalLoginRepository = null,
        IIdentityUnitOfWork? unitOfWork = null,
        IDateTimeProvider? clock = null
    )
    {
        _handoffStore = handoffStore;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _federationOptions = federationOptions;
        _l = localizer;
        _adminRepository = adminRepository;
        _customerAccountRepository = customerAccountRepository;
        _accountRevocationCache = accountRevocationCache;
        _tenantRepository = tenantRepository;
        _externalLoginRepository = externalLoginRepository;
        _unitOfWork = unitOfWork;
        _clock = clock ?? new DateTimeProvider();
    }

    /// <inheritdoc />
    public async Task<Result<ExternalAuthHandoffResultDto>> Handle(
        RedeemExternalAuthHandoffCommand request,
        CancellationToken ct
    )
    {
        if (!_federationOptions.Value.IsUnifiedHandoffActive)
        {
            return Result.Failure<ExternalAuthHandoffResultDto>(
                Error.Forbidden("SSO_HANDOFF_DISABLED", _l["auth.ssoHandoffDisabled"])
            );
        }

        if (string.IsNullOrWhiteSpace(request.Code) || string.IsNullOrWhiteSpace(request.State))
        {
            return Result.Failure<ExternalAuthHandoffResultDto>(
                Error.Unauthorized("SSO_HANDOFF_INVALID", _l["auth.ssoHandoffInvalid"])
            );
        }

        string? normalizedCallerOrigin = null;
        if (!string.IsNullOrWhiteSpace(request.RequestOrigin))
        {
            if (
                !Uri.TryCreate(request.RequestOrigin.Trim(), UriKind.Absolute, out var originUri)
                || !string.IsNullOrEmpty(originUri.UserInfo)
                || (originUri.Scheme != Uri.UriSchemeHttps && originUri.Scheme != Uri.UriSchemeHttp)
            )
            {
                return Result.Failure<ExternalAuthHandoffResultDto>(
                    Error.Forbidden("INVALID_RETURN_ORIGIN", "Caller origin is not valid.")
                );
            }

            normalizedCallerOrigin = originUri.GetLeftPart(UriPartial.Authority);
        }

        var consumed = await _handoffStore.ConsumeAsync(request.Code, request.State, ct);
        if (!consumed.Succeeded)
        {
            return consumed.Status == ExternalAuthHandoffConsumeStatus.StateMismatch
                ? Result.Failure<ExternalAuthHandoffResultDto>(
                    Error.Unauthorized(
                        "SSO_HANDOFF_STATE_MISMATCH",
                        _l["auth.ssoHandoffStateMismatch"]
                    )
                )
                : Result.Failure<ExternalAuthHandoffResultDto>(
                    Error.Unauthorized("SSO_HANDOFF_INVALID", _l["auth.ssoHandoffInvalid"])
                );
        }

        var ticket = consumed.Ticket!;
        if (!AccountPrincipalTypes.IsValidFamily(ticket.PrincipalType))
        {
            return Result.Failure<ExternalAuthHandoffResultDto>(
                Error.Unauthorized(ErrorCodes.SessionRevoked, _l["session.revoked"])
            );
        }

        var isLink = string.Equals(
            ticket.Purpose,
            ExternalAuthPurposes.Link,
            StringComparison.OrdinalIgnoreCase
        );

        if (isLink)
            return await RedeemLinkAsync(ticket, ct);

        if (!ticket.RequiresWorkspaceSelection && !ticket.Requires2FA)
        {
            if (!string.IsNullOrWhiteSpace(ticket.ReturnOrigin))
            {
                if (normalizedCallerOrigin is null)
                {
                    return Result.Failure<ExternalAuthHandoffResultDto>(
                        Error.Forbidden(
                            "MISSING_CALLER_ORIGIN",
                            "Caller origin header is required to redeem SSO handoff."
                        )
                    );
                }

                if (
                    !string.Equals(
                        normalizedCallerOrigin,
                        ticket.ReturnOrigin.Trim(),
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    return Result.Failure<ExternalAuthHandoffResultDto>(
                        Error.Forbidden(
                            "CROSS_TENANT_ORIGIN_FORBIDDEN",
                            "Caller origin does not match handoff destination."
                        )
                    );
                }
            }

            if (
                !string.IsNullOrEmpty(ticket.BrowserBindingHash)
                || _federationOptions.Value.IsUnifiedHandoffActive
            )
            {
                if (
                    !ExternalAuthTokenHash.VerifyBindingHash(
                        ticket.BrowserBindingHash,
                        request.BrowserBindingNonce
                    )
                )
                {
                    return Result.Failure<ExternalAuthHandoffResultDto>(
                        Error.Forbidden(
                            "SSO_LOGIN_CSRF_MISMATCH",
                            "SSO login browser binding verification failed."
                        )
                    );
                }
            }
        }

        if (!ticket.RequiresWorkspaceSelection && !ticket.Requires2FA)
        {
            var eligibilityError = await ValidateLivePrincipalEligibilityAsync(ticket, ct);
            if (eligibilityError is not null)
                return Result.Failure<ExternalAuthHandoffResultDto>(eligibilityError);

            // Eligibility checks can outlast the pre-issued access token. Compare at JWT precision.
            if (
                ticket.ExpiresAt is not { } expiry
                || expiry.Ticks / TimeSpan.TicksPerSecond
                    <= _clock.UtcNow.Ticks / TimeSpan.TicksPerSecond
            )
                return Result.Failure<ExternalAuthHandoffResultDto>(
                    Error.Unauthorized("SSO_HANDOFF_INVALID", _l["auth.ssoHandoffInvalid"])
                );
        }

        return new ExternalAuthHandoffResultDto(
            Purpose: ExternalAuthPurposes.Login,
            Protocol: ticket.Protocol,
            ReturnOrigin: ticket.ReturnOrigin,
            ReturnPath: ReturnPathSanitizer.Sanitize(ticket.ReturnPath, "/"),
            TargetTenantId: ticket.TargetTenantId.HasValue
                ? _idEncryption.Encrypt(ticket.TargetTenantId.Value)
                : null,
            TargetTenantCode: ticket.TargetTenantCode,
            Type: ticket.PrincipalType,
            Linked: false,
            RequiresWorkspaceSelection: ticket.RequiresWorkspaceSelection,
            AvailableWorkspaces: ticket.AvailableWorkspaces,
            Token: ticket.WorkspaceSelectionToken,
            ProviderName: ticket.ProviderName,
            Email: ticket.Email,
            ProviderKey: ticket.ProviderKey,
            IdentityProviderId: ticket.IdentityProviderId,
            Requires2FA: ticket.Requires2FA,
            TwoFactorPendingToken: ticket.TwoFactorPendingToken,
            AccessToken: ticket.RequiresWorkspaceSelection || ticket.Requires2FA
                ? null
                : ticket.AccessToken,
            RefreshToken: ticket.RequiresWorkspaceSelection || ticket.Requires2FA
                ? null
                : ticket.RefreshToken,
            ExpiresAt: ticket.RequiresWorkspaceSelection || ticket.Requires2FA
                ? null
                : ticket.ExpiresAt,
            SubscriptionStatus: ticket.SubscriptionStatus,
            GracePhase: ticket.GracePhase,
            EditionName: ticket.EditionName,
            MustChangePassword: ticket.MustChangePassword,
            RequireMfaEnrollment: ticket.RequireMfaEnrollment,
            StaySignedIn: ticket.StaySignedIn
        );
    }
}
