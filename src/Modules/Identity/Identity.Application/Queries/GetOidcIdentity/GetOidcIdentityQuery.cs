using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Interfaces;
using AstraFlow.Mediator;

namespace Identity.Application.Queries.GetOidcIdentity;

/// <summary>
/// Query criteria record used to fetch records for get oidc identity query.
/// Contains fields such as RefreshToken, Id.
/// </summary>
public sealed record GetOidcIdentityQuery(string RefreshToken) : IQuery<Result<OidcIdentityDto>>;

/// <summary>
/// Defines utility methods and parameters for the Oidc Identity Dto component within the identity, billing, or system layers.
/// </summary>
public record OidcIdentityDto(Guid Id, string Username, bool IsAdmin, Guid? TenantId);

/// <summary>
/// Executes read operations to resolve the <see cref="GetOidcIdentity"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public class GetOidcIdentityQueryHandler
    : IRequestHandler<GetOidcIdentityQuery, Result<OidcIdentityDto>>
{
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IUserRepository _userRepository;
    private readonly ILocalizer _l;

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
