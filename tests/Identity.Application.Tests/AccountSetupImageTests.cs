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
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

/// <summary>
/// Unit tests verifying profile image processing and length safeguards during account activation.
/// </summary>
public sealed class AccountSetupImageTests
{
    private readonly IUserRepository _adminRepository = Substitute.For<IUserRepository>();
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

        _adminRepository
            .TryConsumeSetupTokenAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result>>>()(ci.Arg<CancellationToken>())
            );

        _passwordHasher.Hash(Arg.Any<string>()).Returns("hashed_password");
    }

    private ActivateAccountCommandHandler CreateActivateHandler(
        IImageService? imageService = null,
        IMediaFileRegistrar? mediaRegistrar = null
    )
    {
        var policyService = Substitute.For<ISecurityPolicyService>();
        policyService
            .GetPasswordPolicyAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new PasswordPolicyDto(8, 128, true, false, true, true, null, 5, true));
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        var mutationService = new PasswordMutationService(
            _passwordHasher,
            _passwordValidator,
            policyService,
            Substitute.For<IPasswordHistoryRepository>(),
            _adminRepository,
            Substitute.For<ICustomerAccountRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            _unitOfWork,
            Substitute.For<IAccountRevocationCache>(),
            Substitute.For<IAuditHubSubscriptionRegistry>(),
            Substitute.For<IAuditService>(),
            Substitute.For<IEmailSender>(),
            Substitute.For<ICurrentUser>(),
            localizer,
            NullLogger<PasswordMutationService>.Instance
        );
        return new ActivateAccountCommandHandler(
            _adminRepository,
            mutationService,
            _unitOfWork,
            imageService: imageService,
            mediaFileRegistrar: mediaRegistrar
        );
    }

    /// <summary>
    /// Verifies base64 profile images submitted during activation are processed via <see cref="IImageService"/> and registered.
    /// </summary>
    [Fact]
    public async Task ActivateAccount_WhenProfileImageIsBase64_ProcessesAndSavesViaImageService()
    {
        var admin = new global::Identity.Domain.Entities.User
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
            .Returns("/FileHost/profile-images/johndoe.webp?v=123");

        var handlerWithImages = CreateActivateHandler(imageService, mediaRegistrar);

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
        admin.ProfileImageUrl.Should().Be("/FileHost/profile-images/johndoe.webp?v=123");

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
                    && r.StoragePath == "/FileHost/profile-images/johndoe.webp?v=123"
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
        var admin = new global::Identity.Domain.Entities.User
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
        var handlerNoImages = CreateActivateHandler();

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
