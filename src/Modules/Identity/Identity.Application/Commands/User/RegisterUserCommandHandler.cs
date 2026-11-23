using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.User;

/// <summary>
/// Executes the business operations for processing the <see cref="RegisterUserCommand"/> command.
/// Integrates with atomic database tracking changes, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class RegisterUserCommandHandler
    : IRequestHandler<RegisterUserCommand, Result<TokenResponse>>
{
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITenantPasswordValidator _passwordValidator;
    private readonly IPasswordMutationService _passwordMutationService;
    private readonly IJwtService _jwtService;
    private readonly ITenantQuotaService _quotaService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="RegisterUserCommandHandler"/> class.
    /// </summary>
    public RegisterUserCommandHandler(
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository,
        ITenantRepository tenantRepository,
        IPasswordHasher passwordHasher,
        ITenantPasswordValidator passwordValidator,
        IPasswordMutationService passwordMutationService,
        IJwtService jwtService,
        ITenantQuotaService quotaService,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer
    )
    {
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
        _tenantRepository = tenantRepository;
        _passwordHasher = passwordHasher;
        _passwordValidator = passwordValidator;
        _passwordMutationService = passwordMutationService;
        _jwtService = jwtService;
        _quotaService = quotaService;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
    }

    /// <summary>
    /// Handles the register user operation.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(
        RegisterUserCommand request,
        CancellationToken ct
    )
    {
        var tenantCode = request.TenantCode?.Trim() ?? string.Empty;
        var tenant = string.IsNullOrEmpty(tenantCode)
            ? null
            : await _tenantRepository.GetByCodeAsync(tenantCode, ct);
        if (
            tenant == null
            || tenant.IsDeleted
            || !tenant.IsActive
            || tenant.IsSuspended
            || tenant.IsInternal
        )
        {
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
            );
        }

        if (await _userRepository.UsernameExistsAsync(request.Username, null, ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["validation.unique", new { field = _l["fields.username"] }]
            );
        }

        if (
            !string.IsNullOrEmpty(request.Email)
            && await _userRepository.EmailExistsAsync(request.Email, null, ct)
        )
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["validation.unique", new { field = _l["fields.email"] }]
            );
        }

        var quotaCheck = await _quotaService.CanCreateUserAsync(tenant.Id, ct);
        if (quotaCheck.IsFailure)
        {
            return Error.Validation(ErrorCodes.QuotaExceeded, quotaCheck.Error.Message);
        }

        var normalizedEmail = string.IsNullOrWhiteSpace(request.Email)
            ? null
            : request.Email.Trim().ToLowerInvariant();
        var passwordResult = await _passwordValidator.ValidateAsync(
            request.Password,
            tenant.Id,
            new PasswordValidationContext(
                TenantId: tenant.Id,
                Email: normalizedEmail,
                Username: request.Username,
                TenantName: tenant.Name,
                TenantCode: tenant.Code
            ),
            ct
        );
        if (passwordResult.IsFailure)
        {
            return passwordResult.Error;
        }

        var now = DateTime.UtcNow;
        var user = new Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = request.Username,
            PasswordHash = _passwordHasher.Hash(request.Password),
            PasswordLastChanged = now,
            Email = normalizedEmail,
            PhoneNumber = request.PhoneNumber,
            TenantId = tenant.Id,
            CreatedAt = now,
        };

        await _userRepository.AddAsync(user, ct);
        await _passwordMutationService.RecordInitialPasswordHistoryAsync(
            PasswordPrincipalType.User,
            user.Id,
            user.PasswordHash,
            tenant.Id,
            ct
        );

        var accessToken = _jwtService.GenerateUserToken(user.Id, user.Username, tenant.Id);
        var refreshTokenValue = _jwtService.GenerateRefreshToken();

        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = refreshTokenValue,
            CreatedAt = now,
            ExpiresAt = now.AddDays(7),
        };

        await _refreshTokenRepository.AddAsync(refreshToken, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.Create,
            System.Text.Json.JsonSerializer.Serialize(
                new { Entity = "User", UserId = user.Id, TenantId = tenant.Id }
            ),
            ct
        );

        return new TokenResponse(
            AccessToken: accessToken,
            RefreshToken: refreshTokenValue,
            ExpiresAt: now.AddHours(1)
        );
    }
}
