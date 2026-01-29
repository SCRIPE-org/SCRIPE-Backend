using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.User;

public sealed class UserLoginCommandHandler : ICommandHandler<UserLoginCommand, TokenResponse>
{
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtService _jwtService;
    private readonly IUnitOfWork _unitOfWork;

    public UserLoginCommandHandler(
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        IPasswordHasher passwordHasher,
        IJwtService jwtService,
        IUnitOfWork unitOfWork)
    {
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _passwordHasher = passwordHasher;
        _jwtService = jwtService;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<TokenResponse>> Handle(UserLoginCommand request, CancellationToken ct)
    {
        var user = await _userRepository.GetByUsernameAsync(request.Username, ct);
        if (user == null)
        {
            return Error.Unauthorized("Invalid username or password");
        }

        if (!user.IsActive)
        {
            return Error.Unauthorized("Account is deactivated");
        }

        if (!_passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            return Error.Unauthorized("Invalid username or password");
        }

        // 2FA Challenge
        if (user.IsTwoFactorEnabled)
        {
            // Return response indicating 2FA is required, without tokens
            return new TokenResponse(
                AccessToken: string.Empty,
                RefreshToken: string.Empty,
                ExpiresAt: DateTime.UtcNow,
                Requires2FA: true
            );
        }

        var accessToken = _jwtService.GenerateUserToken(user.Id, user.Username);
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = refreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            DeviceInfo = request.DeviceInfo,
            IpAddress = request.IpAddress,
            IsActive = true
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);

        user.LastLoginAt = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(ct);

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1)
        );
    }
}
