using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using OpenIddict.Abstractions;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Atomically revokes a single OpenIddict permanent authorization, revokes all linked tokens,
/// and records a distributed fast-reject revocation stamp. Foreign, wrong-tenant,
/// wrong-principal-type, already-revoked, and missing IDs all return <c>404 NotFound</c>.
/// </summary>
public sealed class WithdrawAccountAppAuthorizationCommandHandler
    : IRequestHandler<WithdrawAccountAppAuthorizationCommand, Result>
{
    private readonly ICurrentUser _currentUser;
    private readonly IOpenIddictAuthorizationManager _authorizationManager;
    private readonly IOpenIddictTokenManager _tokenManager;
    private readonly IOpenIddictApplicationManager _applicationManager;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICacheService _cache;
    private readonly IAuditService _auditService;
    private readonly ILogger<WithdrawAccountAppAuthorizationCommandHandler> _logger;
    private readonly IOAuthApplicationRepository? _oauthApplicationRepository;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of <see cref="WithdrawAccountAppAuthorizationCommandHandler"/>.
    /// </summary>
    public WithdrawAccountAppAuthorizationCommandHandler(
        ICurrentUser currentUser,
        IOpenIddictAuthorizationManager authorizationManager,
        IOpenIddictTokenManager tokenManager,
        IOpenIddictApplicationManager applicationManager,
        IIdentityUnitOfWork unitOfWork,
        ICacheService cache,
        IAuditService auditService,
        ILogger<WithdrawAccountAppAuthorizationCommandHandler> logger,
        IOAuthApplicationRepository? oauthApplicationRepository = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _currentUser = currentUser;
        _authorizationManager = authorizationManager;
        _tokenManager = tokenManager;
        _applicationManager = applicationManager;
        _unitOfWork = unitOfWork;
        _cache = cache;
        _auditService = auditService;
        _logger = logger;
        _oauthApplicationRepository = oauthApplicationRepository;
        _rlsElevation = rlsElevation;
    }

    /// <inheritdoc />
    public async Task<Result> Handle(
        WithdrawAccountAppAuthorizationCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid subjectId || subjectId == Guid.Empty)
            return Error.Unauthorized(ErrorCodes.Unauthorized, "Authentication is required.");

        var principalType = _currentUser.IsOperationalUser
            ? AccountPrincipalTypes.User
            : AccountPrincipalTypes.CustomerAccount;
        var callerTenantId = _currentUser.ClaimTenantId;

        if (
            principalType == AccountPrincipalTypes.CustomerAccount
            && (!callerTenantId.HasValue || callerTenantId.Value == Guid.Empty)
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "A valid tenant context is required for customer account authorizations."
            );
        }

        var authorizationId = request.AuthorizationId?.Trim() ?? string.Empty;
        if (authorizationId.Length == 0)
            return Error.NotFound(ErrorCodes.NotFound, "App authorization not found.");

        string? clientId = null;
        var foundOwnedValid = false;
        var stampTtl = OidcGrantConstants.MinimumRevocationStampLifetime;

        using (
            _rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "WithdrawAccountAppAuthorization.OpenIddictStore"
            )
        )
        {
            var authorization = await _authorizationManager.FindByIdAsync(authorizationId, ct);
            if (authorization is null)
                return Error.NotFound(ErrorCodes.NotFound, "App authorization not found.");

            var status = await _authorizationManager.GetStatusAsync(authorization, ct);
            var subject = await _authorizationManager.GetSubjectAsync(authorization, ct);
            var properties = await _authorizationManager.GetPropertiesAsync(authorization, ct);

            if (
                !string.Equals(status, OpenIddictConstants.Statuses.Valid, StringComparison.Ordinal)
                || !OidcAuthorizationOwnership.Matches(
                    subject,
                    properties,
                    subjectId,
                    principalType,
                    callerTenantId
                )
            )
            {
                return Error.NotFound(ErrorCodes.NotFound, "App authorization not found.");
            }

            var appId = await _authorizationManager.GetApplicationIdAsync(authorization, ct);
            if (!string.IsNullOrWhiteSpace(appId))
            {
                var app = await _applicationManager.FindByIdAsync(appId, ct);
                if (app is not null)
                    clientId = await _applicationManager.GetClientIdAsync(app, ct);
            }

            if (
                !string.IsNullOrWhiteSpace(clientId)
                && _oauthApplicationRepository is not null
            )
            {
                var oauthApp = await _oauthApplicationRepository.GetByClientIdIgnoreFiltersAsync(
                    clientId,
                    ct
                );
                if (oauthApp is not null)
                {
                    var accessLifetime =
                        oauthApp.AccessTokenLifetimeMinutes > 0
                            ? TimeSpan.FromMinutes(oauthApp.AccessTokenLifetimeMinutes)
                                .Add(TimeSpan.FromDays(1))
                            : TimeSpan.Zero;
                    var refreshLifetime =
                        oauthApp.RefreshTokenLifetimeDays > 0
                            ? TimeSpan.FromDays(oauthApp.RefreshTokenLifetimeDays + 1)
                            : TimeSpan.Zero;

                    if (accessLifetime > stampTtl)
                        stampTtl = accessLifetime;
                    if (refreshLifetime > stampTtl)
                        stampTtl = refreshLifetime;
                }
            }

            var cacheWriteFailed = false;
            try
            {
                await _unitOfWork.ExecuteInTransactionAsync(
                    async txCt =>
                    {
                        var revoked = await _authorizationManager.TryRevokeAsync(
                            authorization,
                            txCt
                        );
                        if (!revoked)
                        {
                            foundOwnedValid = false;
                            return;
                        }

                        // Materialize linked tokens first so relational providers without MARS
                        // (e.g. Npgsql, SqlClient) close the query DataReader before TryRevokeAsync
                        // executes updates on the same scoped IdentityDbContext.
                        var linkedTokens = new List<object>();
                        await foreach (
                            var linkedToken in _tokenManager.FindByAuthorizationIdAsync(
                                authorizationId,
                                txCt
                            )
                        )
                        {
                            linkedTokens.Add(linkedToken);
                        }

                        foreach (var linkedToken in linkedTokens)
                        {
                            await _tokenManager.TryRevokeAsync(linkedToken, txCt);
                        }
                        try
                        {
                            await _cache.SetAsync(
                                OidcGrantConstants.RevokedAuthorizationCacheKey(authorizationId),
                                "1",
                                stampTtl,
                                txCt
                            );
                        }
                        catch (Exception ex)
                        {
                            cacheWriteFailed = true;
                            _logger.LogError(
                                ex,
                                "Failed to persist distributed revocation stamp for OIDC authorization {AuthorizationId}. Rolling back revocation transaction.",
                                authorizationId
                            );
                            throw;
                        }

                        foundOwnedValid = true;
                    },
                    ct
                );
            }
            catch (Exception) when (cacheWriteFailed)
            {
                return Error.ServiceUnavailable(
                    "OidcGrant.RevocationUnavailable",
                    "Authorization revocation could not be finalized across active caches. Please retry."
                );
            }
        }

        if (!foundOwnedValid)
            return Error.NotFound(ErrorCodes.NotFound, "App authorization not found.");

        await _auditService.LogSecurityEventAsync(
            "Account.OAuthAuthorizationWithdrawn",
            JsonSerializer.Serialize(
                new
                {
                    SubjectId = subjectId,
                    PrincipalType = principalType,
                    TenantId = callerTenantId,
                    ClientId = clientId,
                    AuthorizationId = authorizationId,
                }
            ),
            ct
        );

        return Result.Success();
    }
}
