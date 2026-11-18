using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mapper;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public sealed class VerifyMagicLinkLoginCommandHandlerTests
{
    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepository =
        Substitute.For<IRefreshTokenRepository>();
    private readonly IJwtService _jwtService = Substitute.For<IJwtService>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IAdminSecurityService _adminSecurityService =
        Substitute.For<IAdminSecurityService>();
    private readonly IAdminPermissionCache _permissionCache =
        Substitute.For<IAdminPermissionCache>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();

    private readonly VerifyMagicLinkLoginCommandHandler _handler;

    public VerifyMagicLinkLoginCommandHandlerTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        _handler = new VerifyMagicLinkLoginCommandHandler(
            _adminRepository,
            _refreshTokenRepository,
            _jwtService,
            _unitOfWork,
            _adminSecurityService,
            _permissionCache,
            _idEncryption,
            _localizer,
            _mapper
        );
    }

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    /// <summary>
    /// Regression test for SF-2: magic-link login must not issue a session for an admin who
    /// has 2FA enabled — it should return the same Requires2FA challenge password login does,
    /// while still consuming the single-use link so it can't be replayed.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldReturnRequires2FA_AndNotIssueTokens_WhenAdminHasTwoFactorEnabled()
    {
        const string rawToken = "raw-magic-link-token";
        var tokenHash = HashToken(rawToken);
        var admin = new Admin
        {
            Id = Guid.NewGuid(),
            Username = "mfa-admin",
            Email = "mfa-admin@example.test",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = true,
            MagicLinkTokenHash = tokenHash,
            MagicLinkTokenExpiry = DateTime.UtcNow.AddMinutes(5),
        };
        _adminRepository
            .GetAllByMagicLinkTokenHashAsync(tokenHash, Arg.Any<CancellationToken>())
            .Returns(new List<Admin> { admin });

        var result = await _handler.Handle(
            new VerifyMagicLinkLoginCommand(rawToken, null, "TestDevice", "127.0.0.1"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Requires2FA.Should().BeTrue();
        result.Value.AccessToken.Should().BeNull();
        result.Value.RefreshToken.Should().BeNull();

        // The link must still be consumed (single-use) even though 2FA blocks the session.
        admin.MagicLinkTokenHash.Should().BeNull();
        admin.MagicLinkTokenExpiry.Should().BeNull();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        await _refreshTokenRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _adminRepository.DidNotReceiveWithAnyArgs().GetWithRolesAsync(default, default);
    }

    [Fact]
    public async Task Handle_ShouldIssueTokens_WhenAdminHasNoTwoFactorEnabled()
    {
        const string rawToken = "raw-magic-link-token-2";
        var tokenHash = HashToken(rawToken);
        var admin = new Admin
        {
            Id = Guid.NewGuid(),
            Username = "plain-admin",
            Email = "plain-admin@example.test",
            IsActive = true,
            IsAccountActivated = true,
            IsTwoFactorEnabled = false,
            MagicLinkTokenHash = tokenHash,
            MagicLinkTokenExpiry = DateTime.UtcNow.AddMinutes(5),
        };
        _adminRepository
            .GetAllByMagicLinkTokenHashAsync(tokenHash, Arg.Any<CancellationToken>())
            .Returns(new List<Admin> { admin });
        _adminRepository.GetWithRolesAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);

        var tokenData = new TokenGenerationModel(
            Roles: new List<string>(),
            Permissions: new List<string>(),
            TenantId: null,
            HierarchyPath: "",
            RestrictedFields: new Dictionary<string, List<string>>(),
            PermissionScopes: new Dictionary<string, string>(),
            IsSystemProtectedAdmin: false
        );
        _adminSecurityService.ExtractTokenData(admin).Returns(tokenData);
        _jwtService
            .GenerateAdminToken(admin.Id, admin.Username, null, "", false)
            .Returns("access-token-xyz");
        _jwtService.GenerateRefreshToken().Returns("refresh-token-xyz");

        var result = await _handler.Handle(
            new VerifyMagicLinkLoginCommand(rawToken, null, "TestDevice", "127.0.0.1"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Requires2FA.Should().BeFalse();
        result.Value.AccessToken.Should().Be("access-token-xyz");
        result.Value.RefreshToken.Should().Be("refresh-token-xyz");
        await _refreshTokenRepository
            .Received(1)
            .AddAsync(
                Arg.Is<RefreshToken>(rt =>
                    rt.AdminId == admin.Id && rt.Token == "refresh-token-xyz"
                ),
                Arg.Any<CancellationToken>()
            );
    }
}
