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

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Executes the business operations for processing the <see cref="RegisterCustomerAccountCommand"/> command.
/// Integrates with atomic database tracking changes, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class RegisterCustomerAccountCommandHandler
    : IRequestHandler<RegisterCustomerAccountCommand, Result<TokenResponse>>
{
    private readonly ICustomerAccountRepository _customerAccountRepository;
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
    private readonly ISessionIssuerService? _sessionIssuerService;

    /// <summary>
    /// Initializes a new instance of the <see cref="RegisterCustomerAccountCommandHandler"/> class.
    /// </summary>
    public RegisterCustomerAccountCommandHandler(
        ICustomerAccountRepository customerAccountRepository,
        IRefreshTokenRepository refreshTokenRepository,
        ITenantRepository tenantRepository,
        IPasswordHasher passwordHasher,
        ITenantPasswordValidator passwordValidator,
        IPasswordMutationService passwordMutationService,
        IJwtService jwtService,
        ITenantQuotaService quotaService,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer,
        ISessionIssuerService? sessionIssuerService = null
    )
    {
        _customerAccountRepository = customerAccountRepository;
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
        _sessionIssuerService = sessionIssuerService;
    }

    /// <summary>
    /// Handles the register user operation.
    /// </summary>
    public async Task<Result<TokenResponse>> Handle(
        RegisterCustomerAccountCommand request,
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

        var customerAccountId = Guid.NewGuid();
        var txResult = await _unitOfWork.ExecuteInTransactionAsync<Result<TokenResponse>>(
            async txCt =>
            {
                if (
                    await _customerAccountRepository.UsernameExistsAsync(
                        request.Username,
                        null,
                        txCt
                    )
                )
                {
                    return Error.Conflict(
                        ErrorCodes.AlreadyExists,
                        _l["validation.unique", new { field = _l["fields.username"] }]
                    );
                }

                if (
                    !string.IsNullOrEmpty(request.Email)
                    && await _customerAccountRepository.EmailExistsAsync(request.Email, null, txCt)
                )
                {
                    return Error.Conflict(
                        ErrorCodes.AlreadyExists,
                        _l["validation.unique", new { field = _l["fields.email"] }]
                    );
                }

                var quotaCheck = await _quotaService.CanCreateCustomerAccountAsync(tenant.Id, txCt);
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
                    txCt
                );
                if (passwordResult.IsFailure)
                {
                    return passwordResult.Error;
                }

                var now = DateTime.UtcNow;
                var customerAccount = new Identity.Domain.Entities.CustomerAccount
                {
                    Id = customerAccountId,
                    Username = request.Username,
                    PasswordHash = _passwordHasher.Hash(request.Password),
                    PasswordLastChanged = now,
                    Email = normalizedEmail,
                    PhoneNumber = request.PhoneNumber,
                    TenantId = tenant.Id,
                    CreatedAt = now,
                };

                await _customerAccountRepository.AddAsync(customerAccount, txCt);
                await _passwordMutationService.RecordInitialPasswordHistoryAsync(
                    PasswordPrincipalType.CustomerAccount,
                    customerAccount.Id,
                    customerAccount.PasswordHash,
                    tenant.Id,
                    txCt
                );

                if (_sessionIssuerService is not null)
                {
                    var session = await _sessionIssuerService.IssueCustomerAccountSessionAsync(
                        new CustomerAccountSessionIssueRequest(
                            CustomerAccount: customerAccount,
                            StaySignedIn: false,
                            EnforceMfaChallenge: false,
                            IssuedAtUtc: new DateTimeOffset(now, TimeSpan.Zero),
                            CheckPasswordExpiry: false,
                            EnforceConcurrentSessionLimit: false,
                            CommitUnitOfWork: true,
                            RecordLoginActivity: true
                        ),
                        txCt
                    );
                    return session.IsFailure
                        ? Result.Failure<TokenResponse>(session.Error)
                        : session.Value.Tokens;
                }

                var accessToken = _jwtService.GenerateCustomerAccountToken(
                    customerAccount.Id,
                    customerAccount.Username,
                    tenant.Id
                );
                var refreshTokenValue = _jwtService.GenerateRefreshToken();

                var refreshToken = new RefreshToken
                {
                    Id = Guid.NewGuid(),
                    CustomerAccountId = customerAccount.Id,
                    TenantId = customerAccount.TenantId,
                    Token = refreshTokenValue,
                    CreatedAt = now,
                    ExpiresAt = now.AddHours(24),
                    AbsoluteExpiresAt = now.AddHours(24),
                };

                await _refreshTokenRepository.AddAsync(refreshToken, txCt);
                await _unitOfWork.SaveChangesAsync(txCt);

                var expiresAt = _jwtService.GetAccessTokenExpiresAtUtc(
                    new DateTimeOffset(now, TimeSpan.Zero)
                );
                if (expiresAt == default)
                {
                    var minutes = _jwtService.ExpiryMinutes > 0 ? _jwtService.ExpiryMinutes : 30;
                    expiresAt = now.AddMinutes(minutes);
                }

                return new TokenResponse(
                    AccessToken: accessToken,
                    RefreshToken: refreshTokenValue,
                    ExpiresAt: expiresAt
                );
            },
            ct
        );

        if (txResult.IsFailure)
        {
            return txResult;
        }

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.Create,
            System.Text.Json.JsonSerializer.Serialize(
                new
                {
                    Entity = "CustomerAccount",
                    CustomerAccountId = customerAccountId,
                    TenantId = tenant.Id,
                }
            ),
            ct
        );

        return txResult;
    }
}
