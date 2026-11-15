using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.GetOidcIdentity;

/// <summary>
/// Executes read operations to resolve the <see cref="GetOidcIdentityQuery"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetOidcIdentityQueryHandler
    : IRequestHandler<GetOidcIdentityQuery, Result<OidcIdentityDto>>
{
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IUserRepository _userRepository;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="GetOidcIdentityQueryHandler"/>.
    /// </summary>
    /// <param name="refreshTokenRepository">Repository for looking up OIDC refresh tokens.</param>
    /// <param name="adminRepository">Repository for querying administrator accounts and workspace memberships.</param>
    /// <param name="userRepository">Repository for retrieving user account details.</param>
    /// <param name="localizer">Service for resolving localized messages.</param>
    public GetOidcIdentityQueryHandler(
        IRefreshTokenRepository refreshTokenRepository,
        IAdminRepository adminRepository,
        IUserRepository userRepository,
        ILocalizer localizer
    )
    {
        _refreshTokenRepository = refreshTokenRepository;
        _adminRepository = adminRepository;
        _userRepository = userRepository;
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
        var refreshToken = await _refreshTokenRepository.GetByTokenAsync(request.RefreshToken);

        if (refreshToken == null || !refreshToken.IsActive)
        {
            return Error.Problem(_l["auth.invalidRefreshToken"] ?? "Invalid refresh token");
        }

        if (refreshToken.AdminId.HasValue)
        {
            var admin = await _adminRepository.GetByIdAsync(refreshToken.AdminId.Value);
            if (admin == null || admin.IsDeleted || !admin.IsActive)
            {
                return Error.Problem(
                    _l["auth.accountDeactivated"] ?? "Admin user not found or inactive"
                );
            }

            return Result<OidcIdentityDto>.Success(
                new OidcIdentityDto(admin.Id, admin.Username, true, admin.TenantId)
            );
        }
        else if (refreshToken.UserId.HasValue)
        {
            var user = await _userRepository.GetByIdAsync(refreshToken.UserId.Value);
            if (user == null || user.IsDeleted || !user.IsActive)
            {
                return Error.Problem(_l["auth.accountDeactivated"] ?? "User not found or inactive");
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
