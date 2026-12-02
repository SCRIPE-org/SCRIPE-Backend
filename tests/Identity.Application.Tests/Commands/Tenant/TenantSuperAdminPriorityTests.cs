using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Signup;
using Identity.Application.Commands.Tenant;
using Identity.Application.Queries.Signup;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Commands.Tenant;

/// <summary>
/// Verifies provisioned tenant roles follow the unified <c>Role.Priority</c> scale
/// (<c>0</c> = highest privilege for <c>{CODE}_SUPER_ADMIN</c>, <c>999</c> for <c>{CODE}_DEFAULT</c>)
/// across admin-created and self-service tenant provisioning flows.
/// </summary>
public sealed class TenantSuperAdminPriorityTests
{
    private const string SignupJwtSecret = "unit-test-signup-hmac-secret-at-least-32-chars";

    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.Arg<string>());
        l.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        l.AlreadyExists(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()}.alreadyExists");
        l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()}.notFound");
        return l;
    }

    [Fact]
    public async Task CreateTenantCommandHandler_ProvisionsSuperAdminRoleWithPriorityZeroAndDefaultRoleWith999()
    {
        var capturedRoles = new List<Role>();
        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo
            .AddAsync(Arg.Do<Role>(r => capturedRoles.Add(r)), Arg.Any<CancellationToken>())
            .Returns(ci => Task.FromResult(ci.Arg<Role>()));

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.CodeExistsAsync("ZAMALEK", null, Arg.Any<CancellationToken>()).Returns(false);

        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.ArgAt<Func<CancellationToken, Task>>(0)(ci.ArgAt<CancellationToken>(1))
            );

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("tenants.create").Returns(true);
        currentUser.CanAccessTenant((Guid?)null).Returns(true);
        currentUser.CanAccessTenant(Arg.Any<Guid>()).Returns(true);
        currentUser.Id.Returns(Guid.NewGuid());

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");

        var passwordHasher = Substitute.For<IPasswordHasher>();
        passwordHasher.Hash(Arg.Any<string>()).Returns("hashed-password");

        var urlResolver = Substitute.For<ITenantUrlResolver>();
        urlResolver
            .GetTenantUrlAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns("https://zamalek.scripe.org/setup-account?token=tok");

        var handler = new CreateTenantCommandHandler(
            tenantRepo,
            roleRepo,
            Substitute.For<IAdminRepository>(),
            idEncryption,
            passwordHasher,
            unitOfWork,
            Substitute.For<ITenantQuotaService>(),
            Substitute.For<IDataScopeService>(),
            Substitute.For<IFeatureChecker>(),
            Substitute.For<IEmailQueue>(),
            currentUser,
            CreateLocalizer(),
            Microsoft.Extensions.Options.Options.Create(
                new TenancySettings { PlatformDomain = "scripe.org" }
            ),
            urlResolver,
            Substitute.For<IAuditService>(),
            NullLogger<CreateTenantCommandHandler>.Instance,
            configuration: new ConfigurationBuilder().Build(),
            tenantDomainRepository: Substitute.For<ITenantDomainRepository>()
        );

        var result = await handler.Handle(
            new CreateTenantCommand(
                Name: "Zamalek SC",
                Code: "zamalek",
                ParentTenantId: null,
                Description: null,
                Address: null,
                AdminEmail: "admin@zamalek.example.com",
                AdminUsername: null,
                EditionId: "enc-ed-1",
                SubscriptionType: "Monthly",
                Currency: "USD",
                PromotionId: null,
                PromoCode: null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        var superRole = capturedRoles
            .Should()
            .ContainSingle(r => r.Code == "ZAMALEK_SUPER_ADMIN")
            .Subject;
        superRole.Priority.Should().Be(0);
        superRole.IsTenantSuperAdmin.Should().BeTrue();

        var defaultRole = capturedRoles
            .Should()
            .ContainSingle(r => r.Code == "ZAMALEK_DEFAULT")
            .Subject;
        defaultRole.Priority.Should().Be(999);
        defaultRole.IsDefaultRole.Should().BeTrue();
    }

    [Fact]
    public async Task RegisterTenantSelfServiceCommandHandler_ProvisionsSuperAdminRoleWithPriorityZeroAndDefaultRoleWith999()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["Jwt:Secret"] = SignupJwtSecret }
            )
            .Build();

        const string email = "founder@pyramids.example.com";
        var otpService = Substitute.For<IOtpService>();
        otpService
            .VerifyOtpAsync(
                email,
                "123456",
                OtpPurpose.SignupEmailVerification,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpVerificationResult(true));

        var otpHandler = new VerifySignupOtpCommandHandler(
            otpService,
            configuration,
            NullLogger<VerifySignupOtpCommandHandler>.Instance
        );
        var token = (
            await otpHandler.Handle(
                new VerifySignupOtpCommand(email, "123456"),
                CancellationToken.None
            )
        )
            .Value
            .VerificationToken!;

        var capturedRoles = new List<Role>();
        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo
            .AddAsync(Arg.Do<Role>(r => capturedRoles.Add(r)), Arg.Any<CancellationToken>())
            .Returns(ci => Task.FromResult(ci.Arg<Role>()));

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.CodeExistsAsync("PYRAMIDS", null, Arg.Any<CancellationToken>()).Returns(false);

        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.ArgAt<Func<CancellationToken, Task>>(0)(ci.ArgAt<CancellationToken>(1))
            );

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt(Arg.Any<string>()).Returns(Guid.NewGuid());
        idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");

        var passwordHasher = Substitute.For<IPasswordHasher>();
        passwordHasher.Hash(Arg.Any<string>()).Returns("hashed-password");

        var cache = Substitute.For<ICacheService>();
        cache
            .TryAddAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var signupPasswordValidator = Substitute.For<ITenantPasswordValidator>();
        signupPasswordValidator
            .ValidateAsync(
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<PasswordValidationContext?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());
        signupPasswordValidator
            .ValidateAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var handler = new RegisterTenantSelfServiceCommandHandler(
            tenantRepo,
            roleRepo,
            Substitute.For<IAdminRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<ISignupSessionRepository>(),
            Substitute.For<IJwtService>(),
            passwordHasher,
            signupPasswordValidator,
            Substitute.For<IPasswordMutationService>(),
            unitOfWork,
            Substitute.For<IAdminSecurityService>(),
            Substitute.For<IAdminPermissionCache>(),
            idEncryption,
            Substitute.For<IEmailSender>(),
            Substitute.For<IAuditService>(),
            configuration,
            CreateLocalizer(),
            Substitute.For<IMapper>(),
            NullLogger<RegisterTenantSelfServiceCommandHandler>.Instance,
            Microsoft.Extensions.Options.Options.Create(
                new TenancySettings { PlatformDomain = "scripe.org" }
            ),
            cache,
            Substitute.For<ITenantDomainRepository>()
        );

        var result = await handler.Handle(
            new RegisterTenantSelfServiceCommand(
                EditionId: "enc-ed-1",
                BillingCycle: "monthly",
                Currency: "USD",
                FullName: "Pyramids Admin",
                Email: email,
                Password: "Password@1234",
                AcceptTerms: true,
                MarketingOptIn: false,
                EmailVerificationToken: token,
                WorkspaceName: "Pyramids FC",
                Subdomain: "pyramids",
                Username: "owner",
                Region: "EG",
                DefaultLocale: "en",
                Timezone: "Africa/Cairo",
                DeviceInfo: null,
                IpAddress: "127.0.0.1",
                CheckoutMode: "checkout"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        var superRole = capturedRoles
            .Should()
            .ContainSingle(r => r.Code == "PYRAMIDS_SUPER_ADMIN")
            .Subject;
        superRole.Priority.Should().Be(0);
        superRole.IsTenantSuperAdmin.Should().BeTrue();

        var defaultRole = capturedRoles
            .Should()
            .ContainSingle(r => r.Code == "PYRAMIDS_DEFAULT")
            .Subject;
        defaultRole.Priority.Should().Be(999);
        defaultRole.IsDefaultRole.Should().BeTrue();
    }
}
