using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.User;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class RefreshTokenCommandHandlerTests
{
    private readonly IRefreshTokenRepository _refreshTokenRepository =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly ICustomerAccountRepository _customerAccountRepository =
        Substitute.For<ICustomerAccountRepository>();
    private readonly IJwtService _jwtService = Substitute.For<IJwtService>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IUserSecurityService _userSecurityService =
        Substitute.For<IUserSecurityService>();
    private readonly IUserPermissionCache _permissionCache = Substitute.For<IUserPermissionCache>();
    private readonly IAccountRevocationCache _accountRevocationCache =
        Substitute.For<IAccountRevocationCache>();
    private readonly ISubscriptionStatusProvider _subscriptionStatusProvider =
        Substitute.For<ISubscriptionStatusProvider>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();

    private readonly RefreshTokenCommandHandler _handler;

    private void ConfigureTransactionExecution() =>
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                call.Arg<Func<CancellationToken, Task<bool>>>()(call.Arg<CancellationToken>())
            );

    private void ConfigureVoidTransactionExecution() =>
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
                call.Arg<Func<CancellationToken, Task>>()(call.Arg<CancellationToken>())
            );

    public RefreshTokenCommandHandlerTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _mapper
            .Map<UserResponse>(Arg.Any<global::Identity.Domain.Entities.User>())
            .Returns(call =>
            {
                var operationalUser = call.Arg<global::Identity.Domain.Entities.User>();
                return new UserResponse(
                    operationalUser.Id.ToString(),
                    operationalUser.Username,
                    operationalUser.FirstName,
                    operationalUser.LastName,
                    operationalUser.PhoneNumber,
                    operationalUser.Email,
                    operationalUser.ProfileImageUrl,
                    operationalUser.IsActive,
                    operationalUser.LastLoginAt,
                    operationalUser.CreatedAt,
                    operationalUser.ModifiedAt,
                    operationalUser.Notes,
                    Array.Empty<UserRoleResponse>(),
                    Array.Empty<string>(),
                    operationalUser.TenantId?.ToString(),
                    null,
                    operationalUser.IsSuperUser,
                    operationalUser.IsProtected,
                    operationalUser.IsAccountActivated,
                    operationalUser.MustChangePassword
                );
            });
        _handler = new RefreshTokenCommandHandler(
            _refreshTokenRepository,
            _userRepository,
            _customerAccountRepository,
            _jwtService,
            _unitOfWork,
            _userSecurityService,
            _permissionCache,
            _accountRevocationCache,
            _subscriptionStatusProvider,
            _localizer,
            _mapper
        );
    }

    private static RefreshToken CreateCustomerAccountToken(
        Guid customerAccountId,
        string value = "valid-refresh-token"
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            CustomerAccountId = customerAccountId,
            Token = value,
            CreatedAt = DateTime.UtcNow.AddHours(-1),
            ExpiresAt = DateTime.UtcNow.AddHours(23),
        };

    /// <summary>
    /// Regression test for SF-5: a deactivated customer account must not be able to keep refreshing their
    /// session — the customer account branch must re-check IsActive the same way the User branch already
    /// does, instead of unconditionally minting a new access token from a stale DB row.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldRejectRefresh_WhenCustomerAccountIsDeactivated()
    {
        var customerAccountId = Guid.NewGuid();
        var token = CreateCustomerAccountToken(customerAccountId);
        var customerAccount = new CustomerAccount
        {
            Id = customerAccountId,
            Username = "deactivated-user",
            TenantId = Guid.NewGuid(),
            IsActive = false,
        };
        _refreshTokenRepository
            .GetByTokenAsync(token.Token, Arg.Any<CancellationToken>())
            .Returns(token);
        _customerAccountRepository
            .GetByIdAsync(customerAccountId, Arg.Any<CancellationToken>())
            .Returns(customerAccount);

        var result = await _handler.Handle(
            new RefreshTokenCommand(
                token.Token,
                "TestDevice",
                "127.0.0.1",
                ExpectedPrincipalType: "customer_account"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AccountDeactivated);
        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    /// <summary>
    /// Regression test for SF-5: a soft-deleted customer account must not be able to keep refreshing
    /// their session either.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldRejectRefresh_WhenCustomerAccountIsSoftDeleted()
    {
        var customerAccountId = Guid.NewGuid();
        var token = CreateCustomerAccountToken(customerAccountId);
        var customerAccount = new CustomerAccount
        {
            Id = customerAccountId,
            Username = "deleted-user",
            TenantId = Guid.NewGuid(),
            IsActive = true,
            IsDeleted = true,
        };
        _refreshTokenRepository
            .GetByTokenAsync(token.Token, Arg.Any<CancellationToken>())
            .Returns(token);
        _customerAccountRepository
            .GetByIdAsync(customerAccountId, Arg.Any<CancellationToken>())
            .Returns(customerAccount);

        var result = await _handler.Handle(
            new RefreshTokenCommand(
                token.Token,
                "TestDevice",
                "127.0.0.1",
                ExpectedPrincipalType: "customer_account"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AccountDeactivated);
        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Handle_ShouldRejectRefresh_WhenAccountCutoffRevokedTheRefreshToken()
    {
        var customerAccountId = Guid.NewGuid();
        var token = CreateCustomerAccountToken(customerAccountId);
        _refreshTokenRepository
            .GetByTokenAsync(token.Token, Arg.Any<CancellationToken>())
            .Returns(token);
        _accountRevocationCache
            .IsTokenRevokedAsync(customerAccountId, token.CreatedAt, Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await _handler.Handle(
            new RefreshTokenCommand(
                token.Token,
                "TestDevice",
                "127.0.0.1",
                ExpectedPrincipalType: "customer_account"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.SessionRevoked);
        await _refreshTokenRepository
            .DidNotReceiveWithAnyArgs()
            .TryRevokeAsync(default, default!, default, default);
        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Handle_ShouldIssueNewToken_WhenCustomerAccountIsActive()
    {
        ConfigureTransactionExecution();
        var customerAccountId = Guid.NewGuid();
        var token = CreateCustomerAccountToken(customerAccountId);
        var customerAccount = new CustomerAccount
        {
            Id = customerAccountId,
            Username = "active-user",
            TenantId = Guid.NewGuid(),
            IsActive = true,
            IsDeleted = false,
        };
        _refreshTokenRepository
            .GetByTokenAsync(token.Token, Arg.Any<CancellationToken>())
            .Returns(token);
        _refreshTokenRepository
            .TryRevokeAsync(
                token.Id,
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _customerAccountRepository
            .GetByIdAsync(customerAccountId, Arg.Any<CancellationToken>())
            .Returns(customerAccount);
        _jwtService
            .GenerateCustomerAccountToken(
                customerAccountId,
                customerAccount.Username,
                customerAccount.TenantId
            )
            .Returns("new-access-token");
        _jwtService.GenerateRefreshToken().Returns("new-refresh-token");

        var result = await _handler.Handle(
            new RefreshTokenCommand(
                token.Token,
                "TestDevice",
                "127.0.0.1",
                ExpectedPrincipalType: "customer_account"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.AccessToken.Should().Be("new-access-token");
        result.Value.RefreshToken.Should().Be("new-refresh-token");
        await _refreshTokenRepository
            .Received(1)
            .AddAsync(
                Arg.Is<RefreshToken>(rt =>
                    rt.CustomerAccountId == customerAccountId && rt.Token == "new-refresh-token"
                ),
                Arg.Any<CancellationToken>()
            );
        await _refreshTokenRepository
            .Received(1)
            .TryRevokeAsync(
                token.Id,
                "Replaced by new token",
                "new-refresh-token",
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ShouldRejectRefresh_WhenCompareAndSetLosesWithoutConfirmedReuse()
    {
        ConfigureTransactionExecution();
        ConfigureVoidTransactionExecution();
        var customerAccountId = Guid.NewGuid();
        var token = CreateCustomerAccountToken(customerAccountId);
        var customerAccount = new CustomerAccount
        {
            Id = customerAccountId,
            Username = "active-user",
            TenantId = Guid.NewGuid(),
            IsActive = true,
            IsDeleted = false,
        };
        _refreshTokenRepository
            .GetByTokenAsync(token.Token, Arg.Any<CancellationToken>())
            .Returns(token);
        _refreshTokenRepository
            .TryRevokeAsync(
                token.Id,
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        _customerAccountRepository
            .GetByIdAsync(customerAccountId, Arg.Any<CancellationToken>())
            .Returns(customerAccount);
        _jwtService
            .GenerateCustomerAccountToken(
                customerAccountId,
                customerAccount.Username,
                customerAccount.TenantId
            )
            .Returns("new-access-token");
        _jwtService.GenerateRefreshToken().Returns("new-refresh-token");

        var result = await _handler.Handle(
            new RefreshTokenCommand(
                token.Token,
                "TestDevice",
                "127.0.0.1",
                ExpectedPrincipalType: "customer_account"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.SessionRevoked);
        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _refreshTokenRepository
            .DidNotReceiveWithAnyArgs()
            .RevokeAllForCustomerAccountAsync(default, default, default);
        await _accountRevocationCache.DidNotReceiveWithAnyArgs().MarkRevokedAsync(default, default);
    }

    [Fact]
    public async Task Handle_ShouldRevokeAccountSessions_WhenCompareAndSetLosesToConfirmedRotation()
    {
        ConfigureTransactionExecution();
        ConfigureVoidTransactionExecution();
        var customerAccountId = Guid.NewGuid();
        var token = CreateCustomerAccountToken(customerAccountId);
        var latest = CreateCustomerAccountToken(customerAccountId);
        latest.RevokedAt = DateTime.UtcNow.AddSeconds(-1);
        latest.ReplacedByToken = "hashed-replacement";
        var reads = 0;
        _refreshTokenRepository
            .GetByTokenAsync(token.Token, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<RefreshToken?>(reads++ == 0 ? token : latest));
        _refreshTokenRepository
            .TryRevokeAsync(
                token.Id,
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        var customerAccount = new CustomerAccount
        {
            Id = customerAccountId,
            Username = "active-user",
            TenantId = Guid.NewGuid(),
            IsActive = true,
            IsDeleted = false,
        };
        _customerAccountRepository
            .GetByIdAsync(customerAccountId, Arg.Any<CancellationToken>())
            .Returns(customerAccount);
        _jwtService
            .GenerateCustomerAccountToken(
                customerAccountId,
                customerAccount.Username,
                customerAccount.TenantId
            )
            .Returns("new-access-token");
        _jwtService.GenerateRefreshToken().Returns("new-refresh-token");

        var result = await _handler.Handle(
            new RefreshTokenCommand(
                token.Token,
                "TestDevice",
                "127.0.0.1",
                ExpectedPrincipalType: "customer_account"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await _refreshTokenRepository
            .Received(1)
            .RevokeAllForCustomerAccountAsync(
                customerAccountId,
                "Refresh token reuse detected",
                Arg.Any<CancellationToken>()
            );
        await _accountRevocationCache
            .Received(1)
            .MarkRevokedAsync(customerAccountId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRevokeAccountSessions_WhenPreviouslyRotatedTokenIsReused()
    {
        var transactionCallbackActive = false;
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(async call =>
            {
                transactionCallbackActive = true;
                try
                {
                    await call.Arg<Func<CancellationToken, Task>>()(call.Arg<CancellationToken>());
                }
                finally
                {
                    transactionCallbackActive = false;
                }
            });
        var customerAccountId = Guid.NewGuid();
        var token = CreateCustomerAccountToken(customerAccountId);
        token.RevokedAt = DateTime.UtcNow.AddMinutes(-1);
        token.ReplacedByToken = "hashed-replacement";
        _refreshTokenRepository
            .GetByTokenAsync(token.Token, Arg.Any<CancellationToken>())
            .Returns(token);
        _accountRevocationCache
            .MarkRevokedAsync(customerAccountId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                transactionCallbackActive.Should().BeTrue();
                return Task.FromResult(DateTimeOffset.UtcNow);
            });

        var result = await _handler.Handle(
            new RefreshTokenCommand(
                token.Token,
                "TestDevice",
                "127.0.0.1",
                ExpectedPrincipalType: "customer_account"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.SessionRevoked);
        await _refreshTokenRepository
            .Received(1)
            .RevokeAllForCustomerAccountAsync(
                customerAccountId,
                "Refresh token reuse detected",
                Arg.Any<CancellationToken>()
            );
        await _accountRevocationCache
            .Received(1)
            .MarkRevokedAsync(customerAccountId, Arg.Any<CancellationToken>());
    }
}
