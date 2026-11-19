using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.GetOidcIdentity;

/// <summary>
/// Executes read operations to resolve the <see cref="GetOidcIdentityQuery"/> query.
/// Validates the refresh token and verifies that the associated Admin or User is active,
/// not soft-deleted, not locked out, and belongs to an active non-suspended tenant.
/// </summary>
public sealed class GetOidcIdentityQueryHandler
    : IRequestHandler<GetOidcIdentityQuery, Result<OidcIdentityDto>>
{
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IUserRepository _userRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetOidcIdentityQueryHandler"/>.
    /// </summary>
    /// <param name="refreshTokenRepository">Repository for looking up OIDC refresh tokens.</param>
    /// <param name="adminRepository">Repository for querying administrator accounts and workspace memberships.</param>
    /// <param name="userRepository">Repository for retrieving user account details.</param>
    /// <param name="tenantRepository">Repository for verifying owning tenant active and suspension state.</param>
    /// <param name="localizer">Service for resolving localized messages.</param>
    public GetOidcIdentityQueryHandler(
        IRefreshTokenRepository refreshTokenRepository,
        IAdminRepository adminRepository,
        IUserRepository userRepository,
        ITenantRepository tenantRepository,
        ILocalizer localizer
    )
    {
        _refreshTokenRepository = refreshTokenRepository;
        _adminRepository = adminRepository;
        _userRepository = userRepository;
        _tenantRepository = tenantRepository;
        _l = localizer;
    }

    /// <summary>
    /// Handles <see cref="GetOidcIdentityQuery"/> and returns the query result.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="cancellationToken">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution output.</returns>
    public async Task<Result<OidcIdentityDto>> Handle(
        GetOidcIdentityQuery request,
        CancellationToken cancellationToken
    )
    {
        var refreshToken = await _refreshTokenRepository.GetByTokenAsync(
            request.RefreshToken,
            cancellationToken
        );

        if (refreshToken == null || !refreshToken.IsActive)
        {
            return Error.Problem(_l["auth.invalidRefreshToken"] ?? "Invalid refresh token");
        }

        var now = DateTime.UtcNow;

        if (refreshToken.AdminId.HasValue)
        {
            var admin = await _adminRepository.GetByIdIgnoreFiltersAsync(
                refreshToken.AdminId.Value,
                cancellationToken
            );
            if (admin == null || admin.IsDeleted || !admin.IsActive || !admin.IsAccountActivated)
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.accountDeactivated"] ?? "Admin user not found or inactive"
                );
            }

            if (admin.LockoutEnd.HasValue && admin.LockoutEnd > now)
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountLocked,
                    _l["auth.accountLocked"] ?? "Account is locked"
                );
            }

            if (admin.TenantId.HasValue)
            {
                if (
                    (
                        admin.Tenant is not null
                        && (
                            admin.Tenant.IsSuspended
                            || !admin.Tenant.IsActive
                            || admin.Tenant.IsDeleted
                        )
                    )
                    || !await _tenantRepository.IsActiveTenantAsync(
                        admin.TenantId.Value,
                        cancellationToken
                    )
                )
                {
                    return Error.Unauthorized(
                        ErrorCodes.AccountDeactivated,
                        _l["auth.tenantSuspended"] ?? "Tenant is suspended or inactive"
                    );
                }
            }

            return Result<OidcIdentityDto>.Success(
                new OidcIdentityDto(admin.Id, admin.Username, true, admin.TenantId)
            );
        }
        else if (refreshToken.UserId.HasValue)
        {
            var user = await _userRepository.GetByIdIgnoreFiltersAsync(
                refreshToken.UserId.Value,
                cancellationToken
            );
            if (user == null || user.IsDeleted || !user.IsActive || !user.IsAccountActivated)
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.accountDeactivated"] ?? "User not found or inactive"
                );
            }

            if (user.LockoutEnd.HasValue && user.LockoutEnd > now)
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountLocked,
                    _l["auth.accountLocked"] ?? "Account is locked"
                );
            }

            if (
                user.TenantId == Guid.Empty
                || (
                    user.Tenant is not null
                    && (user.Tenant.IsSuspended || !user.Tenant.IsActive || user.Tenant.IsDeleted)
                )
                || !await _tenantRepository.IsActiveTenantAsync(user.TenantId, cancellationToken)
            )
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.tenantSuspended"] ?? "Tenant is suspended or inactive"
                );
            }

            return Result<OidcIdentityDto>.Success(
                new OidcIdentityDto(user.Id, user.Username, false, user.TenantId)
            );
        }

        return Error.Problem(
            _l["auth.invalidRefreshToken"] ?? "Invalid refresh token user association"
        );
    }
}
