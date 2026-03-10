using Core.Application.Common;
using Identity.Domain.Interfaces;
using MediatR;

namespace Identity.Application.Queries.GetOidcIdentity;

public record GetOidcIdentityQuery(string RefreshToken) : IRequest<Result<OidcIdentityDto>>;

public record OidcIdentityDto(Guid Id, string Username, bool IsAdmin, Guid? TenantId);

public class GetOidcIdentityQueryHandler
    : IRequestHandler<GetOidcIdentityQuery, Result<OidcIdentityDto>>
{
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IUserRepository _userRepository;

    public GetOidcIdentityQueryHandler(
        IRefreshTokenRepository refreshTokenRepository,
        IAdminRepository adminRepository,
        IUserRepository userRepository
    )
    {
        _refreshTokenRepository = refreshTokenRepository;
        _adminRepository = adminRepository;
        _userRepository = userRepository;
    }

    public async Task<Result<OidcIdentityDto>> Handle(
        GetOidcIdentityQuery request,
        CancellationToken cancellationToken
    )
    {
        var refreshToken = await _refreshTokenRepository.GetByTokenAsync(request.RefreshToken);

        if (refreshToken == null || !refreshToken.IsActive)
        {
            return Result<OidcIdentityDto>.Failure("Invalid refresh token");
        }

        if (refreshToken.AdminId.HasValue)
        {
            var admin = await _adminRepository.GetByIdAsync(refreshToken.AdminId.Value);
            if (admin == null || admin.IsDeleted || !admin.IsActive)
            {
                return Result<OidcIdentityDto>.Failure("Admin user not found or inactive");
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
                return Result<OidcIdentityDto>.Failure("User not found or inactive");
            }

            return Result<OidcIdentityDto>.Success(
                new OidcIdentityDto(user.Id, user.Username, false, user.TenantId)
            );
        }

        return Result<OidcIdentityDto>.Failure("Invalid refresh token user association");
    }
}
