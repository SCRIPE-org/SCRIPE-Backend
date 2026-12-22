using System.Security.Cryptography;
using System.Text;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Queries.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

/// <summary>
/// Unit tests covering setup token validation and initial account activation flows.
/// </summary>
public sealed class AccountSetupCommandHandlerTests
{
    private readonly IUserRepository _adminRepository = Substitute.For<IUserRepository>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly ITenantPasswordValidator _passwordValidator =
        Substitute.For<ITenantPasswordValidator>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ISecurityPolicyService _securityPolicyService =
        Substitute.For<ISecurityPolicyService>();
    private readonly IAuditService _auditService = Substitute.For<IAuditService>();
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();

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
        _idEncryption.Encrypt(_tenantId).Returns("enc-" + _tenantId);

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

        var defaultPolicy = new PasswordPolicyDto(8, 128, true, false, true, true, null, 5, true);
        _securityPolicyService
            .GetPasswordPolicyAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(defaultPolicy);

        _passwordValidator
            .GetPasswordPolicyAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new TenantPasswordPolicyDto(8, true, true, true));

        _passwordValidator
            .ValidateAsync(
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<PasswordValidationContext?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());
        _passwordValidator
            .ValidateAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        _passwordHasher.Hash(Arg.Any<string>()).Returns("hashed_password");

        _validateHandler = new ValidateSetupTokenQueryHandler(
            _adminRepository,
            _securityPolicyService,
            _idEncryption
        );

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        var mutationService = new PasswordMutationService(
            _passwordHasher,
            _passwordValidator,
            _securityPolicyService,
            Substitute.For<IPasswordHistoryRepository>(),
            _adminRepository,
            Substitute.For<ICustomerAccountRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            _unitOfWork,
            Substitute.For<IAccountRevocationCache>(),
            Substitute.For<IAuditHubSubscriptionRegistry>(),
            _auditService,
            _emailSender,
            Substitute.For<ICurrentUser>(),
            localizer,
            NullLogger<PasswordMutationService>.Instance
        );

        _activateHandler = new ActivateAccountCommandHandler(
            _adminRepository,
            mutationService,
            _unitOfWork
        );
    }

    /// <summary>
    /// Verifies a valid setup token returns expected admin identity and profile metadata.
    /// </summary>
    [Fact]
    public async Task ValidateToken_WhenValid_ReturnsAdminInfoAndProfileFields()
    {
        var admin = new global::Identity.Domain.Entities.User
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
        result.Value.TenantId.Should().Be("enc-" + _tenantId);
        result.Value.PasswordPolicy.Should().NotBeNull();
        result.Value.PasswordMinLength.Should().Be(8);
    }

    /// <summary>
    /// Verifies an expired setup token returns an invalid result with blank PII fields.
    /// </summary>
    [Fact]
    public async Task ValidateToken_WhenExpired_ReturnsInvalidWithErrorMessage()
    {
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = _adminId,
            TenantId = _tenantId,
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
        result.Value.AdminUsername.Should().BeEmpty();
        result.Value.Email.Should().BeEmpty();
        result.Value.TenantName.Should().BeEmpty();
        result.Value.TenantId.Should().BeNull();
        result.Value.PasswordPolicy.Should().BeNull();
        result.Value.ErrorMessage.Should().Contain("expired");
    }

    /// <summary>
    /// Verifies account activation hashes the password, updates profile fields, audits, and clears setup tokens.
    /// </summary>
    [Fact]
    public async Task ActivateAccount_WhenValid_UpdatesPasswordAndProfileFieldsAndClearsToken()
    {
        var admin = new global::Identity.Domain.Entities.User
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
            ProfileImageUrl: "/api/files/admins/new-avatar.jpg"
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
        admin.ProfileImageUrl.Should().Be("/api/files/admins/new-avatar.jpg");

        _adminRepository.Received(1).MarkPasswordCredentialsUpdated(admin);
        await _adminRepository
            .Received(1)
            .TryConsumeSetupTokenAsync(
                _adminId,
                _tokenHash,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _auditService
            .Received(1)
            .LogSecurityEventAsync(
                AuditEventTypes.AccountActivated,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Verifies mismatched passwords during activation return a standardized 422 validation error.
    /// </summary>
    [Fact]
    public async Task ActivateAccount_WhenPasswordsDoNotMatch_ReturnsError()
    {
        var command = new ActivateAccountCommand(RawToken, "P@ssword123!", "DifferentPassword!");

        var result = await _activateHandler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Message.Should().Contain("match");
    }

    /// <summary>
    /// Verifies setup token validation rejects admins belonging to suspended or inactive tenants without leaking PII.
    /// </summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task ValidateToken_WhenTenantSuspendedOrInactive_ReturnsInvalidAndBlanksPii(
        bool isSuspended,
        bool isActive
    )
    {
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = _adminId,
            TenantId = _tenantId,
            Tenant = new Tenant
            {
                Id = _tenantId,
                Name = "Suspended Club",
                Code = "SUSP",
                IsSuspended = isSuspended,
                IsActive = isActive,
            },
            Username = "club_admin",
            Email = "admin@suspended.test",
            IsAccountActivated = false,
            AccountSetupTokenHash = _tokenHash,
            AccountSetupTokenExpiry = DateTime.UtcNow.AddHours(2),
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
        result.Value.AdminUsername.Should().BeEmpty();
        result.Value.Email.Should().BeEmpty();
        result.Value.TenantName.Should().BeEmpty();
        result.Value.PasswordPolicy.Should().BeNull();
    }

    /// <summary>
    /// Verifies custom-fields setup query blocks inactive, locked, or suspended-tenant invitations before querying custom fields.
    /// </summary>
    [Fact]
    public async Task GetSetupAccountCustomFields_WhenAdminInactiveLockedOrTenantSuspended_ReturnsEmptyWithoutQueryingFields()
    {
        var customFieldService = Substitute.For<ISetupAccountCustomFieldService>();
        var queryHandler = new GetSetupAccountCustomFieldsQueryHandler(
            _adminRepository,
            customFieldService
        );

        var candidates = new[]
        {
            new global::Identity.Domain.Entities.User
            {
                Id = _adminId,
                IsActive = false,
                AccountSetupTokenHash = _tokenHash,
                AccountSetupTokenExpiry = DateTime.UtcNow.AddHours(2),
            },
            new global::Identity.Domain.Entities.User
            {
                Id = _adminId,
                IsActive = true,
                AccountSetupTokenFailedAttempts = PasswordResetToken.MaxVerificationAttempts,
                AccountSetupTokenHash = _tokenHash,
                AccountSetupTokenExpiry = DateTime.UtcNow.AddHours(2),
            },
            new global::Identity.Domain.Entities.User
            {
                Id = _adminId,
                IsActive = true,
                TenantId = _tenantId,
                Tenant = new Tenant
                {
                    Id = _tenantId,
                    IsSuspended = true,
                    IsActive = true,
                },
                AccountSetupTokenHash = _tokenHash,
                AccountSetupTokenExpiry = DateTime.UtcNow.AddHours(2),
            },
        };

        foreach (var candidate in candidates)
        {
            _adminRepository
                .GetBySetupTokenHashAsync(_tokenHash, Arg.Any<CancellationToken>())
                .Returns(candidate);

            var response = await queryHandler.Handle(
                new GetSetupAccountCustomFieldsQuery(RawToken),
                CancellationToken.None
            );

            response.IsSuccess.Should().BeTrue();
            response.Value.Should().BeEmpty();
        }

        await customFieldService
            .DidNotReceive()
            .GetFieldsForSetupAsync(
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Verifies custom-field persistence and profile-image processing do not run when atomic setup-token consumption loses a concurrent race.
    /// </summary>
    [Fact]
    public async Task ActivateAccount_WhenTokenConsumptionFails_DoesNotPersistCustomFieldsOrProfileImage()
    {
        var customFieldService = Substitute.For<ISetupAccountCustomFieldService>();
        var imageService = Substitute.For<IImageService>();
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        var mutationService = new PasswordMutationService(
            _passwordHasher,
            _passwordValidator,
            _securityPolicyService,
            Substitute.For<IPasswordHistoryRepository>(),
            _adminRepository,
            Substitute.For<ICustomerAccountRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            _unitOfWork,
            Substitute.For<IAccountRevocationCache>(),
            Substitute.For<IAuditHubSubscriptionRegistry>(),
            _auditService,
            _emailSender,
            Substitute.For<ICurrentUser>(),
            localizer,
            NullLogger<PasswordMutationService>.Instance
        );
        var handler = new ActivateAccountCommandHandler(
            _adminRepository,
            mutationService,
            _unitOfWork,
            customFieldService,
            imageService
        );

        var admin = new global::Identity.Domain.Entities.User
        {
            Id = _adminId,
            Username = "johndoe",
            Email = "john@example.com",
            IsAccountActivated = false,
            AccountSetupTokenHash = _tokenHash,
            AccountSetupTokenExpiry = DateTime.UtcNow.AddHours(2),
        };
        _adminRepository
            .GetBySetupTokenHashAsync(_tokenHash, Arg.Any<CancellationToken>())
            .Returns(admin);
        _adminRepository
            .TryConsumeSetupTokenAsync(
                _adminId,
                _tokenHash,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var result = await handler.Handle(
            new ActivateAccountCommand(
                RawToken,
                "P@ssword123!",
                "P@ssword123!",
                ProfileImageUrl: "data:image/png;base64,iVBORw0KGgo=",
                CustomFieldValues: new Dictionary<string, object?> { ["badge"] = "42" }
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.OtpInvalidOrExpired);
        await customFieldService
            .DidNotReceiveWithAnyArgs()
            .SaveFieldsFromSetupAsync(default!, default, default, default!, default);
        await imageService
            .DidNotReceiveWithAnyArgs()
            .ProcessAndSaveAsync(default!, default!, default!, default!, default, default, default);
    }
}
