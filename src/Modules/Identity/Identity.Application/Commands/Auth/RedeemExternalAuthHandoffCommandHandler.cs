using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Options;
using Microsoft.Extensions.Options;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handles <see cref="RedeemExternalAuthHandoffCommand"/> with atomic single-use claim,
/// constant-time <c>State</c> validation, strict <c>purpose == "link"</c> caller identity
/// verification (zero tokens minted), and sanitized <c>ReturnPath</c> propagation.
/// </summary>
public sealed class RedeemExternalAuthHandoffCommandHandler
    : IRequestHandler<RedeemExternalAuthHandoffCommand, Result<ExternalAuthHandoffResultDto>>
{
    private readonly IExternalAuthHandoffStore _handoffStore;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOptions<CentralFederationOptions> _federationOptions;
    private readonly ILocalizer _l;

    /// <summary>Initializes a new instance of <see cref="RedeemExternalAuthHandoffCommandHandler"/>.</summary>
    public RedeemExternalAuthHandoffCommandHandler(
        IExternalAuthHandoffStore handoffStore,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IOptions<CentralFederationOptions> federationOptions,
        ILocalizer localizer
    )
    {
        _handoffStore = handoffStore;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _federationOptions = federationOptions;
        _l = localizer;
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
        var isLink = string.Equals(
            ticket.Purpose,
            ExternalAuthPurposes.Link,
            StringComparison.OrdinalIgnoreCase
        );

        if (isLink)
        {
            if (
                !_currentUser.IsAuthenticated
                || _currentUser.Id is not { } callerId
                || ticket.ExpectedLinkAdminId is not { } expectedLinkAdminId
                || callerId != expectedLinkAdminId
            )
            {
                return Result.Failure<ExternalAuthHandoffResultDto>(
                    Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"])
                );
            }

            return new ExternalAuthHandoffResultDto(
                Purpose: ExternalAuthPurposes.Link,
                Protocol: ticket.Protocol,
                ReturnOrigin: ticket.ReturnOrigin,
                ReturnPath: ReturnPathSanitizer.Sanitize(ticket.ReturnPath, "/account/security"),
                TargetTenantId: ticket.TargetTenantId.HasValue
                    ? _idEncryption.Encrypt(ticket.TargetTenantId.Value)
                    : null,
                TargetTenantCode: ticket.TargetTenantCode,
                Type: ticket.PrincipalType ?? "admin",
                Linked: ticket.Linked,
                ProviderName: ticket.ProviderName,
                Email: ticket.Email,
                ProviderKey: ticket.ProviderKey,
                IdentityProviderId: ticket.IdentityProviderId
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
            Type: ticket.PrincipalType ?? "admin",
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
            AccessToken: ticket.RequiresWorkspaceSelection || ticket.Requires2FA ? null : ticket.AccessToken,
            RefreshToken: ticket.RequiresWorkspaceSelection || ticket.Requires2FA ? null : ticket.RefreshToken,
            ExpiresAt: ticket.RequiresWorkspaceSelection || ticket.Requires2FA ? null : ticket.ExpiresAt,
            SubscriptionStatus: ticket.SubscriptionStatus,
            GracePhase: ticket.GracePhase,
            EditionName: ticket.EditionName,
            MustChangePassword: ticket.MustChangePassword,
            RequireMfaEnrollment: ticket.RequireMfaEnrollment,
            StaySignedIn: ticket.StaySignedIn
        );
    }
}
