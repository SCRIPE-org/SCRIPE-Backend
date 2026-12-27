using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for <see cref="ExternalLoginCommand"/> (built-in social providers: Google, Facebook, Apple, Microsoft).
/// Resolution order:
/// 1. Existing <c>ExternalLogin(ProviderName, ProviderKey)</c> binding first.
/// 2. Verified-email auto-linking only when <c>EmailVerified</c> is true, the email uniquely resolves to
///    a single tenant user, and that user is not already bound to a different subject for this provider.
/// 3. Enforces tenant suspension, account active/activated state, <c>LockoutEnd</c>, and user TOTP 2FA via
///    a user-bound <see cref="ITwoFactorPendingTicketService"/> ticket.
/// </summary>
public sealed partial class ExternalLoginCommandHandler
    : IRequestHandler<ExternalLoginCommand, Result<TokenResponse>>
{
    private readonly IExternalAuthService _externalAuthService;
    private readonly IExternalLoginRepository _externalLoginRepository;
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IJwtService _jwtService;
    private readonly ITwoFactorPendingTicketService _pendingTickets;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ISessionIssuerService? _sessionIssuerService;
    private readonly IAuditService? _auditService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExternalLoginCommandHandler"/> class.
    /// </summary>
    public ExternalLoginCommandHandler(
        IExternalAuthService externalAuthService,
        IExternalLoginRepository externalLoginRepository,
        ICustomerAccountRepository customerAccountRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IJwtService jwtService,
        ITwoFactorPendingTicketService pendingTickets,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer,
        ISessionIssuerService? sessionIssuerService = null,
        IAuditService? auditService = null
    )
    {
        _externalAuthService = externalAuthService;
        _externalLoginRepository = externalLoginRepository;
        _customerAccountRepository = customerAccountRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _jwtService = jwtService;
        _pendingTickets = pendingTickets;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _sessionIssuerService = sessionIssuerService;
        _auditService = auditService;
    }

    /// <summary>
    /// Handles the external login operation.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(
        ExternalLoginCommand request,
        CancellationToken ct
    )
    {
        var providerName = request.Provider.Trim().ToLowerInvariant();

        // 1. Cryptographically validate the external provider token
        var externalUser = await _externalAuthService.ValidateTokenAsync(
            providerName,
            request.Token,
            ct
        );

        if (externalUser is null || string.IsNullOrWhiteSpace(externalUser.ProviderId))
        {
            await TryLogExternalAttemptAsync(providerName, false, "Invalid external token");
            return Result.Failure<TokenResponse>(
                Error.Unauthorized(ErrorCodes.InvalidCredentials, _l["auth.invalidCredentials"])
            );
        }

        // 2. Resolve by (ProviderName, ProviderKey) FIRST — never trust email before stable subject binding
        Identity.Domain.Entities.CustomerAccount? customerAccount;
        var shouldCreateLink = false;

        var existingLogin = await _externalLoginRepository.GetByProviderAsync(
            providerName,
            externalUser.ProviderId,
            ct
        );

        if (existingLogin is not null)
        {
            // An ExternalLogin bound to an User must never authenticate a User
            if (existingLogin.CustomerAccountId is not { } linkedCustomerAccountId)
            {
                return Result.Failure<TokenResponse>(
                    Error.Unauthorized("NO_LINKED_ACCOUNT", _l["sso.noLinkedAccount"])
                );
            }

            customerAccount = await _customerAccountRepository.GetByIdTrackedWithTenantAsync(linkedCustomerAccountId, ct);
            if (customerAccount is null || customerAccount.IsDeleted)
            {
                return Result.Failure<TokenResponse>(
                    Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"])
                );
            }
        }
        else
        {
            // 3. Verified-email auto-linking ONLY when the provider explicitly proved email ownership
            if (string.IsNullOrWhiteSpace(externalUser.Email) || !externalUser.EmailVerified)
            {
                return Result.Failure<TokenResponse>(
                    Error.Unauthorized("NO_LINKED_ACCOUNT", _l["sso.noLinkedAccount"])
                );
            }

            var matchingCustomerAccounts = await _customerAccountRepository.FindByEmailAcrossTenantsAsync(
                externalUser.Email,
                ct
            );

            if (matchingCustomerAccounts.Count == 0)
            {
                return Result.Failure<TokenResponse>(
                    Error.Unauthorized("NO_LINKED_ACCOUNT", _l["sso.noLinkedAccount"])
                );
            }

            // Reject ambiguous cross-tenant (or duplicate) email matches — built-in social login carries no tenant hint
            if (matchingCustomerAccounts.Count > 1 || matchingCustomerAccounts[0].TenantId == Guid.Empty)
            {
                return Result.Failure<TokenResponse>(
                    Error.Validation(ErrorCodes.TenantInvalidContext, _l["auth.invalidTenantId"])
                );
            }

            customerAccount = matchingCustomerAccounts[0];

            // Subject-swap guard: never silently re-bind a user already linked to this provider with a different subject
            var existingProviderLink =
                await _externalLoginRepository.GetByCustomerAccountAndProviderAsync(
                    customerAccount.Id,
                    providerName,
                    ct
                );
            if (
                existingProviderLink is not null
                && !string.Equals(
                    existingProviderLink.ProviderKey,
                    externalUser.ProviderId,
                    StringComparison.Ordinal
                )
            )
            {
                return Result.Failure<TokenResponse>(
                    Error.Validation(ErrorCodes.ValidationFailed, _l["sso.subjectMismatch"])
                );
            }

            shouldCreateLink = existingProviderLink is null;
        }

        // 4. Security gates — enforce tenant suspension, active state, and lockout before linking or issuing tokens
        var gateFailure = ValidateAccountEligibility(customerAccount);
        if (gateFailure is not null)
        {
            await TryLogExternalAttemptAsync(customerAccount.Username, false, gateFailure.Message);
            return Result.Failure<TokenResponse>(gateFailure);
        }

        return await IssueExternalSessionAsync(
            customerAccount,
            externalUser,
            providerName,
            shouldCreateLink,
            request,
            ct
        );
    }
}
