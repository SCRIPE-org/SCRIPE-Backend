using System.Security.Cryptography;
using System.Text;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

/// <summary>
/// Unit tests verifying profile image processing and length safeguards during account activation.
/// </summary>
public sealed class AccountSetupImageTests
{
    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly ITenantPasswordValidator _passwordValidator =
        Substitute.For<ITenantPasswordValidator>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();

    private readonly Guid _adminId = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();
    private const string RawToken = "secure-setup-token-12345";
    private readonly string _tokenHash;

    /// <summary>
    /// Initializes mock password policy and hashing dependencies for account activation image tests.
    /// </summary>
    public AccountSetupImageTests()
    {
        _tokenHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(RawToken)));

        _passwordValidator
            .GetPasswordPolicyAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new TenantPasswordPolicyDto(8, true, true, true));

        _passwordValidator
            .ValidateAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        _passwordHasher.Hash(Arg.Any<string>()).Returns("hashed_password");
    }

    /// <summary>
    /// Verifies base64 profile images submitted during activation are processed via <see cref="IImageService"/> and registered.
    /// </summary>
    [Fact]
    public async Task ActivateAccount_WhenProfileImageIsBase64_ProcessesAndSavesViaImageService()
    {
        var admin = new Admin
        {
            Id = _adminId,
            TenantId = _tenantId,
            Username = "johndoe",
            Email = "john@example.com",
            IsAccountActivated = false,
            AccountSetupTokenHash = _tokenHash,
            AccountSetupTokenExpiry = DateTime.UtcNow.AddHours(2),
        };

        _adminRepository
            .GetBySetupTokenHashAsync(_tokenHash, Arg.Any<CancellationToken>())
            .Returns(admin);

        var imageService = Substitute.For<IImageService>();
        var mediaRegistrar = Substitute.For<IMediaFileRegistrar>();
        imageService
            .ProcessAndSaveAsync(
                Arg.Any<Stream>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<long>(),
                Arg.Any<CancellationToken>()
            )
            .Returns("/FileHost/admins-images/johndoe.webp?v=123");

        var handlerWithImages = new ActivateAccountCommandHandler(
            _adminRepository,
            _passwordHasher,
            _passwordValidator,
            _unitOfWork,
            imageService: imageService,
            mediaFileRegistrar: mediaRegistrar
        );

        // Small 1x1 png base64
        var base64Png =
            "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";

        var command = new ActivateAccountCommand(
            RawToken,
            "P@ssword123!",
            "P@ssword123!",
            FirstName: "John",
            ProfileImageUrl: base64Png
        );

        var result = await handlerWithImages.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Success.Should().BeTrue();
        admin.ProfileImageUrl.Should().Be("/FileHost/admins-images/johndoe.webp?v=123");

        await imageService
            .Received(1)
            .ProcessAndSaveAsync(
                Arg.Any<Stream>(),
                "johndoe.png",
                "johndoe",
                "profile-image",
                256,
                2 * 1024 * 1024,
                Arg.Any<CancellationToken>()
            );

        await mediaRegistrar
            .Received(1)
            .RegisterAsync(
                Arg.Is<MediaFileRegistration>(r =>
                    r.Name == "johndoe"
                    && r.StoragePath == "/FileHost/admins-images/johndoe.webp?v=123"
                ),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Verifies oversized profile image strings are nullified when no image service is configured to protect column limits.
    /// </summary>
    [Fact]
    public async Task ActivateAccount_WhenProfileImageExceeds500CharsWithoutImageService_DoesNotExceedVarcharLimit()
    {
        var admin = new Admin
        {
            Id = _adminId,
            TenantId = _tenantId,
            Username = "johndoe",
            Email = "john@example.com",
            IsAccountActivated = false,
            AccountSetupTokenHash = _tokenHash,
            AccountSetupTokenExpiry = DateTime.UtcNow.AddHours(2),
        };

        _adminRepository
            .GetBySetupTokenHashAsync(_tokenHash, Arg.Any<CancellationToken>())
            .Returns(admin);

        // Handler without image service
        var handlerNoImages = new ActivateAccountCommandHandler(
            _adminRepository,
            _passwordHasher,
            _passwordValidator,
            _unitOfWork
        );

        var longString = new string('a', 600);

        var command = new ActivateAccountCommand(
            RawToken,
            "P@ssword123!",
            "P@ssword123!",
            FirstName: "John",
            ProfileImageUrl: longString
        );

        var result = await handlerNoImages.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Success.Should().BeTrue();
        admin.ProfileImageUrl.Should().BeNull(); // Nullified to protect column limit
    }
}
