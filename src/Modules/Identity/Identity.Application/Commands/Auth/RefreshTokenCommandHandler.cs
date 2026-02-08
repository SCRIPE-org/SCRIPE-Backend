using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for refresh token command
/// </summary>
public sealed class RefreshTokenCommandHandler : ICommandHandler<RefreshTokenCommand, TokenResponse>
{
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IUserRepository _userRepository;
    private readonly IJwtService _jwtService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAdminSecurityService _adminSecurityService;

    public RefreshTokenCommandHandler(
        IRefreshTokenRepository refreshTokenRepository,
        IAdminRepository adminRepository,
        IUserRepository userRepository,
        IJwtService jwtService,
        IUnitOfWork unitOfWork,
        IAdminSecurityService adminSecurityService
    )
    {
        _refreshTokenRepository = refreshTokenRepository;
        _adminRepository = adminRepository;
        _userRepository = userRepository;
        _jwtService = jwtService;
        _unitOfWork = unitOfWork;
        _adminSecurityService = adminSecurityService;
    }

    public async Task<Result<TokenResponse>> Handle(
        RefreshTokenCommand request,
        CancellationToken ct
    )
    {
        var token = await _refreshTokenRepository.GetByTokenAsync(request.RefreshToken, ct);

        if (token == null)
            return Error.Unauthorized("Invalid refresh token");

        if (token.RevokedAt.HasValue)
            return Error.Unauthorized("Token has been revoked");

        if (token.ExpiresAt < DateTime.UtcNow)
            return Error.Unauthorized("Token has expired");

        token.RevokedAt = DateTime.UtcNow;
        token.RevokedReason = "Replaced by new token";

        string accessToken;
        string newRefreshTokenValue = _jwtService.GenerateRefreshToken();

        var newRefreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            AdminId = token.AdminId,
            UserId = token.UserId,
            Token = newRefreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
            IsActive = true,
        };

        token.ReplacedByToken = newRefreshTokenValue;

        if (token.AdminId.HasValue)
        {
            var admin = await _adminRepository.GetWithRolesAsync(token.AdminId.Value, ct);
            if (admin == null)
                return Error.Unauthorized("Admin not found");

            // Extract security data using the shared service
            var tokenData = _adminSecurityService.ExtractTokenData(admin);

            accessToken = _jwtService.GenerateAdminToken(
                admin.Id,
                admin.Username,
                tokenData.Roles,
                tokenData.Permissions,
                tokenData.TenantId,
                tokenData.HierarchyPath,
                tokenData.RestrictedFields,
                tokenData.PermissionScopes
            );
        }
        else if (token.UserId.HasValue)
        {
            var user = await _userRepository.GetByIdAsync(token.UserId.Value, ct);
            if (user == null)
                return Error.Unauthorized("User not found");

            accessToken = _jwtService.GenerateUserToken(user.Id, user.Username);
        }
        else
        {
            return Error.Unauthorized("Invalid token");
        }

        await _refreshTokenRepository.AddAsync(newRefreshToken, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: newRefreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1)
        );
    }
}
