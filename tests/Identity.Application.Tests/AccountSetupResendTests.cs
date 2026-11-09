using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class AccountSetupResendTests
{
    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ITenantHierarchyService _tenantHierarchyService =
        Substitute.For<ITenantHierarchyService>();
    private readonly IAccountSetupService _accountSetupService =
        Substitute.For<IAccountSetupService>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
    private readonly ITenantUrlResolver _urlResolver = Substitute.For<ITenantUrlResolver>();
    private readonly ICacheService _cacheService = Substitute.For<ICacheService>();

    private readonly ResendAccountSetupEmailCommandHandler _commandHandler;
    private readonly AccountSetupService _service;

    private readonly Guid _adminId = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();
    private const string EncryptedAdminId = "enc-admin-123";

    public AccountSetupResendTests()
    {
        _idEncryption.TryDecrypt(EncryptedAdminId).Returns(_adminId);

        _commandHandler = new ResendAccountSetupEmailCommandHandler(
            _adminRepository,
            _idEncryption,
            _currentUser,
            _tenantHierarchyService,
            _accountSetupService,
            NullLogger<ResendAccountSetupEmailCommandHandler>.Instance
        );

        _service = new AccountSetupService(
            _adminRepository,
            _unitOfWork,
            _emailSender,
            _urlResolver,
            _cacheService,
            NullLogger<AccountSetupService>.Instance
        );
    }

    [Fact]
    public async Task Handle_WhenAdminIdInvalid_ReturnsValidationError()
    {
        var command = new ResendAccountSetupEmailCommand("invalid-encrypted-id");
        _idEncryption.TryDecrypt("invalid-encrypted-id").Returns((Guid?)null);

        var result = await _commandHandler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
    }

    [Fact]
    public async Task Handle_WhenAdminNotFound_ReturnsNotFoundError()
    {
        var command = new ResendAccountSetupEmailCommand(EncryptedAdminId);
        _adminRepository
            .GetByIdForAccountSetupAsync(_adminId, Arg.Any<CancellationToken>())
            .Returns((Admin?)null);

        var result = await _commandHandler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_WhenTenantAdminResendsForOtherTenant_ReturnsForbidden()
    {
        var callerTenantId = Guid.NewGuid();
        var targetTenantId = Guid.NewGuid();

        _currentUser.TenantId.Returns(callerTenantId);

        var admin = new Admin
        {
            Id = _adminId,
            TenantId = targetTenantId,
            Email = "admin@other.com",
            Username = "other_admin",
            IsAccountActivated = false,
        };

        _adminRepository
            .GetByIdForAccountSetupAsync(_adminId, Arg.Any<CancellationToken>())
            .Returns(admin);

        _tenantHierarchyService
            .IsDescendantOrSameAsync(callerTenantId, targetTenantId, Arg.Any<CancellationToken>())
            .Returns(false);

        var command = new ResendAccountSetupEmailCommand(EncryptedAdminId);
        var result = await _commandHandler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Handle_WhenPlatformAdminResendsForTenantAdmin_Succeeds()
    {
        // Platform admin: TenantId == null
        _currentUser.TenantId.Returns((Guid?)null);

        var admin = new Admin
        {
            Id = _adminId,
            TenantId = _tenantId,
            Email = "admin@tenant.com",
            Username = "tenant_admin",
            IsAccountActivated = false,
        };

        _adminRepository
            .GetByIdForAccountSetupAsync(_adminId, Arg.Any<CancellationToken>())
            .Returns(admin);

        _accountSetupService
            .ResendSetupEmailAsync(admin, Arg.Any<CancellationToken>())
            .Returns(
                new AccountSetupResendResult(true, true, "a***n@tenant.com", 60, "Setup link sent.")
            );

        var command = new ResendAccountSetupEmailCommand(EncryptedAdminId);
        var result = await _commandHandler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task ResendSetupEmailAsync_WhenCooldownActive_ReturnsRemainingSecondsWithoutResending()
    {
        var admin = new Admin
        {
            Id = _adminId,
            TenantId = _tenantId,
            Email = "user@example.com",
            Username = "user",
            IsAccountActivated = false,
        };

        var sent20SecondsAgo = DateTime.UtcNow.AddSeconds(-20);
        _cacheService
            .GetAsync<AccountSetupCooldownState>(
                Arg.Is<string>(k => k.Contains(_adminId.ToString())),
                Arg.Any<CancellationToken>()
            )
            .Returns(new AccountSetupCooldownState(sent20SecondsAgo));

        var result = await _service.ResendSetupEmailAsync(admin, CancellationToken.None);

        result.Success.Should().BeFalse();
        result.EmailSent.Should().BeFalse();
        result.CooldownRemainingSeconds.Should().BeInRange(35, 41);
        result.Message.Should().Contain("seconds before requesting another email");
    }

    [Fact]
    public async Task ResendSetupEmailAsync_WhenHourlyLimitReached_ReturnsMaxLimitError()
    {
        var admin = new Admin
        {
            Id = _adminId,
            TenantId = _tenantId,
            Email = "user@example.com",
            Username = "user",
            IsAccountActivated = false,
        };

        // No cooldown active
        _cacheService
            .GetAsync<AccountSetupCooldownState>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((AccountSetupCooldownState?)null);

        // 3 emails already sent in current window
        _cacheService
            .GetAsync<AccountSetupRateLimitState>(
                Arg.Is<string>(k => k.Contains(_adminId.ToString())),
                Arg.Any<CancellationToken>()
            )
            .Returns(new AccountSetupRateLimitState(3, DateTime.UtcNow.AddMinutes(-30)));

        var result = await _service.ResendSetupEmailAsync(admin, CancellationToken.None);

        result.Success.Should().BeFalse();
        result.EmailSent.Should().BeFalse();
        result.Message.Should().Contain("maximum resend limit (3 per hour) has been reached");
    }

    [Fact]
    public async Task ResendSetupEmailAsync_WhenValid_DispatchesEmailAndSetsCooldown()
    {
        var tenant = new Tenant
        {
            Id = _tenantId,
            Code = "ACME",
            Name = "Acme Corp",
        };

        var admin = new Admin
        {
            Id = _adminId,
            TenantId = _tenantId,
            Tenant = tenant,
            Email = "user@acme.com",
            Username = "acme_user",
            IsAccountActivated = false,
        };

        _cacheService
            .GetAsync<AccountSetupCooldownState>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((AccountSetupCooldownState?)null);

        _cacheService
            .GetAsync<AccountSetupRateLimitState>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((AccountSetupRateLimitState?)null);

        _urlResolver
            .GetTenantUrlAsync(_tenantId, "ACME", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("https://acme.scripe.org/setup-account?token=test");

        var roleSender = Substitute.For<IEmailSender>();
        _emailSender.ForRole(EmailSenderRole.Support).Returns(roleSender);

        var result = await _service.ResendSetupEmailAsync(admin, CancellationToken.None);

        result.Success.Should().BeTrue();
        result.EmailSent.Should().BeTrue();
        admin.AccountSetupTokenHash.Should().NotBeNullOrEmpty();
        admin.AccountSetupTokenExpiry.Should().BeAfter(DateTime.UtcNow.AddHours(23));

        _adminRepository.Received(1).Update(admin);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        await _cacheService
            .Received(1)
            .SetAsync(
                Arg.Is<string>(k => k.Contains(_adminId.ToString()) && k.Contains("cooldown")),
                Arg.Any<AccountSetupCooldownState>(),
                TimeSpan.FromSeconds(60),
                Arg.Any<CancellationToken>()
            );
    }
}
