using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.User;

public sealed class RegisterUserCommandHandler : ICommandHandler<RegisterUserCommand, TokenResponse>
{
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtService _jwtService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly Microsoft.Extensions.Localization.IStringLocalizer<Core.Application.Resources.SharedResources> _localizer;

    public RegisterUserCommandHandler(
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        ITenantRepository tenantRepository,
        IPasswordHasher passwordHasher,
        IJwtService jwtService,
        IUnitOfWork unitOfWork,
        Microsoft.Extensions.Localization.IStringLocalizer<Core.Application.Resources.SharedResources> localizer)
    {
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _tenantRepository = tenantRepository;
        _passwordHasher = passwordHasher;
        _jwtService = jwtService;
        _unitOfWork = unitOfWork;
        _localizer = localizer;
    }

    public async Task<Result<TokenResponse>> Handle(RegisterUserCommand request, CancellationToken ct)
    {
        if (await _userRepository.UsernameExistsAsync(request.Username, null, ct))
        {
            return Error.Conflict(_localizer["Username_Already_Exists"]);
        }

        if (!string.IsNullOrEmpty(request.Email) && await _userRepository.EmailExistsAsync(request.Email, null, ct))
        {
            return Error.Conflict(_localizer["Email_Already_Exists"]);
        }

        if (request.TenantId.HasValue)
        {
            var tenant = await _tenantRepository.GetByIdAsync(request.TenantId.Value, ct);
            if (tenant == null)
            {
                return Error.Validation("Invalid Tenant ID provided");
            }
        }

        var user = new Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = request.Username,
            PasswordHash = _passwordHasher.Hash(request.Password),
            Email = request.Email,
            PhoneNumber = request.PhoneNumber,
            TenantId = request.TenantId,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await _userRepository.AddAsync(user, ct);

        var accessToken = _jwtService.GenerateUserToken(user.Id, user.Username);
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = refreshTokenValue,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            IsActive = true
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: DateTime.UtcNow.AddHours(1)
        );
    }
}
