using System.Security.Cryptography;
using System.Text;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Queries.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

/// <summary>
/// Unit tests covering setup token validation and initial account activation flows.
/// </summary>
public sealed class AccountSetupCommandHandlerTests
{
    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly ITenantPasswordValidator _passwordValidator =
        Substitute.For<ITenantPasswordValidator>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();

    private readonly ValidateSetupTokenQueryHandler _validateHandler;
    private readonly ActivateAccountCommandHandler _activateHandler;

    private readonly Guid _adminId = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();
    private const string RawToken = "secure-setup-token-12345";
    private readonly string _tokenHash;

    /// <summary>
    /// Initializes query and command handlers for account setup validation and activation tests.
    /// </summary>
    public AccountSetupCommandHandlerTests()
    {
        _tokenHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(RawToken)));
        _idEncryption.Encrypt(_adminId).Returns("enc-" + _adminId);

        _passwordValidator
            .GetPasswordPolicyAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new TenantPasswordPolicyDto(8, true, true, true));

        _passwordValidator
            .ValidateAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        _passwordHasher.Hash(Arg.Any<string>()).Returns("hashed_password");

        _validateHandler = new ValidateSetupTokenQueryHandler(
            _adminRepository,
            _passwordValidator,
            _idEncryption
        );

        _activateHandler = new ActivateAccountCommandHandler(
            _adminRepository,
            _passwordHasher,
            _passwordValidator,
            _unitOfWork
        );
    }

    /// <summary>
    /// Verifies a valid setup token returns expected admin identity and profile metadata.
    /// </summary>
    [Fact]
    public async Task ValidateToken_WhenValid_ReturnsAdminInfoAndProfileFields()
    {
        var admin = new Admin
        {
            Id = _adminId,
            TenantId = _tenantId,
            Username = "johndoe",
            Email = "john@example.com",
            FirstName = "John",
            LastName = "Doe",
            PhoneNumber = "+1234567890",
            ProfileImageUrl = "https://example.com/avatar.png",
            IsAccountActivated = false,
            AccountSetupTokenHash = _tokenHash,
            AccountSetupTokenExpiry = DateTime.UtcNow.AddHours(24),
        };

        _adminRepository
            .GetBySetupTokenHashAsync(_tokenHash, Arg.Any<CancellationToken>())
            .Returns(admin);

        var result = await _validateHandler.Handle(
            new ValidateSetupTokenQuery(RawToken),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.IsValid.Should().BeTrue();
        result.Value.AdminUsername.Should().Be("johndoe");
        result.Value.Email.Should().Be("john@example.com");
        result.Value.FirstName.Should().Be("John");
        result.Value.LastName.Should().Be("Doe");
        result.Value.PhoneNumber.Should().Be("+1234567890");
        result.Value.ProfileImageUrl.Should().Be("https://example.com/avatar.png");
        result.Value.AdminId.Should().Be("enc-" + _adminId);
        result.Value.TenantId.Should().Be(_tenantId);
        result.Value.PasswordMinLength.Should().Be(8);
    }

    /// <summary>
    /// Verifies an expired setup token returns an invalid result with an expiration message.
    /// </summary>
    [Fact]
    public async Task ValidateToken_WhenExpired_ReturnsInvalidWithErrorMessage()
    {
        var admin = new Admin
        {
            Id = _adminId,
            Username = "johndoe",
            Email = "john@example.com",
            IsAccountActivated = false,
            AccountSetupTokenHash = _tokenHash,
            AccountSetupTokenExpiry = DateTime.UtcNow.AddMinutes(-5),
        };

        _adminRepository
            .GetBySetupTokenHashAsync(_tokenHash, Arg.Any<CancellationToken>())
            .Returns(admin);

        var result = await _validateHandler.Handle(
            new ValidateSetupTokenQuery(RawToken),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.IsValid.Should().BeFalse();
        result.Value.ErrorMessage.Should().Contain("expired");
    }

    /// <summary>
    /// Verifies account activation hashes the password, updates profile fields, and clears setup tokens.
    /// </summary>
    [Fact]
    public async Task ActivateAccount_WhenValid_UpdatesPasswordAndProfileFieldsAndClearsToken()
    {
        var admin = new Admin
        {
            Id = _adminId,
            Username = "johndoe",
            Email = "john@example.com",
            FirstName = "Initial",
            LastName = "Name",
            IsAccountActivated = false,
            AccountSetupTokenHash = _tokenHash,
            AccountSetupTokenExpiry = DateTime.UtcNow.AddHours(2),
        };

        _adminRepository
            .GetBySetupTokenHashAsync(_tokenHash, Arg.Any<CancellationToken>())
            .Returns(admin);

        var command = new ActivateAccountCommand(
            RawToken,
            "P@ssword123!",
            "P@ssword123!",
            FirstName: "UpdatedFirst",
            LastName: "UpdatedLast",
            PhoneNumber: "+9876543210",
            ProfileImageUrl: "https://example.com/new-avatar.jpg"
        );

        var result = await _activateHandler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Success.Should().BeTrue();

        admin.IsAccountActivated.Should().BeTrue();
        admin.AccountSetupTokenHash.Should().BeNull();
        admin.AccountSetupTokenExpiry.Should().BeNull();
        admin.PasswordHash.Should().Be("hashed_password");
        admin.FirstName.Should().Be("UpdatedFirst");
        admin.LastName.Should().Be("UpdatedLast");
        admin.PhoneNumber.Should().Be("+9876543210");
        admin.ProfileImageUrl.Should().Be("https://example.com/new-avatar.jpg");

        _adminRepository.Received(1).Update(admin);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Verifies mismatched passwords during activation return an error result.
    /// </summary>
    [Fact]
    public async Task ActivateAccount_WhenPasswordsDoNotMatch_ReturnsError()
    {
        var command = new ActivateAccountCommand(RawToken, "P@ssword123!", "DifferentPassword!");

        var result = await _activateHandler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Success.Should().BeFalse();
        result.Value.ErrorMessage.Should().Contain("match");
    }
}
