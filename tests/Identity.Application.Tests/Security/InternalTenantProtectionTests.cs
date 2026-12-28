using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.ReferenceData;
using Identity.Application.Abstractions;
using Identity.Application.Commands.CustomerAccount;
using Identity.Application.Commands.Signup;
using Identity.Application.Commands.Tenant;
using Identity.Application.DTOs.Auth;
using Identity.Application.Queries.Signup;
using Identity.Application.Tests.Architecture;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Security tests proving that public customer account registration cannot target internal/inactive/suspended
/// tenants and that reserved subdomains/tenant codes are enforced uniformly across signup and user creation.
/// </summary>
public sealed class InternalTenantProtectionTests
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

    private static IConfiguration BuildConfiguration(params string[] customReservedSubdomains)
    {
        var values = new Dictionary<string, string?> { ["Jwt:Secret"] = SignupJwtSecret };
        for (var i = 0; i < customReservedSubdomains.Length; i++)
        {
            values[$"Signup:ReservedSubdomains:{i}"] = customReservedSubdomains[i];
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    private static async Task<string> CreateEmailVerificationTokenAsync(
        string email,
        IConfiguration configuration
    )
    {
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
        var result = await otpHandler.Handle(
            new VerifySignupOtpCommand(email, "123456"),
            CancellationToken.None
        );
        return result.Value.VerificationToken!;
    }

    private static RegisterCustomerAccountCommandHandler CreateRegisterCustomerAccountHandler(
        ITenantRepository tenantRepo,
        out ICustomerAccountRepository customerAccountRepo,
        out IIdentityUnitOfWork unitOfWork
    )
    {
        customerAccountRepo = Substitute.For<ICustomerAccountRepository>();
        customerAccountRepo
            .UsernameExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(false);
        customerAccountRepo
            .EmailExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var refreshTokenRepo = Substitute.For<IRefreshTokenRepository>();
        var passwordHasher = Substitute.For<IPasswordHasher>();
        passwordHasher.Hash(Arg.Any<string>()).Returns("hashed-password");

        var jwtService = Substitute.For<IJwtService>();
        jwtService
            .GenerateCustomerAccountToken(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<Guid>())
            .Returns("user-access-token");
        jwtService.GenerateRefreshToken().Returns("user-refresh-token");

        var quotaService = Substitute.For<ITenantQuotaService>();
        quotaService
            .CanCreateCustomerAccountAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<TokenResponse>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<TokenResponse>>>>()(
                    ci.Arg<CancellationToken>()
                )
            );
        var passwordValidator = Substitute.For<ITenantPasswordValidator>();
        passwordValidator
            .ValidateAsync(
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<PasswordValidationContext?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());
        passwordValidator
            .ValidateAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        return new RegisterCustomerAccountCommandHandler(
            customerAccountRepo,
            refreshTokenRepo,
            tenantRepo,
            passwordHasher,
            passwordValidator,
            Substitute.For<IPasswordMutationService>(),
            jwtService,
            quotaService,
            unitOfWork,
            Substitute.For<IAuditService>(),
            CreateLocalizer()
        );
    }

    private static CheckSubdomainAvailabilityQueryHandler CreateCheckSubdomainHandler(
        IConfiguration configuration,
        ITenantDomainRepository? domainRepo = null,
        ITenantRepository? tenantRepo = null
    )
    {
        domainRepo ??= Substitute.For<ITenantDomainRepository>();
        tenantRepo ??= Substitute.For<ITenantRepository>();

        return new CheckSubdomainAvailabilityQueryHandler(
            domainRepo,
            tenantRepo,
            configuration,
            NullLogger<CheckSubdomainAvailabilityQueryHandler>.Instance,
            Microsoft.Extensions.Options.Options.Create(
                new TenancySettings { PlatformDomain = "scripe.org" }
            )
        );
    }

    private static RegisterTenantSelfServiceCommandHandler CreateSelfServiceHandler(
        IConfiguration configuration,
        ITenantRepository tenantRepo,
        IIdentityUnitOfWork unitOfWork,
        ITenantDomainRepository? domainRepo = null
    )
    {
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

        return new RegisterTenantSelfServiceCommandHandler(
            tenantRepo,
            Substitute.For<IRoleRepository>(),
            Substitute.For<IUserRepository>(),
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<ISignupSessionRepository>(),
            Substitute.For<IJwtService>(),
            passwordHasher,
            signupPasswordValidator,
            Substitute.For<IPasswordMutationService>(),
            unitOfWork,
            Substitute.For<IUserSecurityService>(),
            Substitute.For<IUserPermissionCache>(),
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
            domainRepo ?? Substitute.For<ITenantDomainRepository>()
        );
    }

    private static CreateTenantCommandHandler CreateCreateTenantHandler(
        ITenantRepository tenantRepo,
        IIdentityUnitOfWork unitOfWork,
        IConfiguration? configuration = null,
        ITenantDomainRepository? domainRepo = null,
        IIdEncryptionService? idEncryptionOverride = null
    )
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("tenants.create").Returns(true);
        currentUser.CanAccessTenant((Guid?)null).Returns(true);
        currentUser.CanAccessTenant(Arg.Any<Guid>()).Returns(true);
        currentUser.Id.Returns(Guid.NewGuid());

        var idEncryption = idEncryptionOverride ?? Substitute.For<IIdEncryptionService>();
        if (idEncryptionOverride is null)
        {
            idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        }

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
            .Returns("https://customer.scripe.org/setup-account?token=tok");

        return new CreateTenantCommandHandler(
            tenantRepo,
            Substitute.For<IRoleRepository>(),
            Substitute.For<IUserRepository>(),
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
            configuration: configuration,
            tenantDomainRepository: domainRepo ?? Substitute.For<ITenantDomainRepository>()
        );
    }

    [Fact]
    public async Task RegisterCustomerAccount_TargetingInternalScripeTenant_ReturnsInvalidIdAndCreatesZeroCustomerAccounts()
    {
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByCodeAsync("SCRIPE", Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = Guid.NewGuid(),
                    Name = InternalTenantConstants.ScripeTenantName,
                    Code = InternalTenantConstants.ScripeTenantCode,
                    Kind = TenantKind.Internal,
                    IsActive = true,
                    IsSuspended = false,
                }
            );

        var handler = CreateRegisterCustomerAccountHandler(
            tenantRepo,
            out var customerAccountRepo,
            out var unitOfWork
        );

        var result = await handler.Handle(
            new RegisterCustomerAccountCommand(
                "attacker",
                "P@ssw0rd!2026",
                "atk@example.com",
                null,
                "SCRIPE"
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await customerAccountRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerAccount>(), Arg.Any<CancellationToken>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task RegisterCustomerAccount_TargetingSuspendedOrInactiveTenant_ReturnsSameGenericInvalidIdAndCreatesZeroCustomerAccounts(
        bool isActive,
        bool isSuspended
    )
    {
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByCodeAsync("MISSING", Arg.Any<CancellationToken>()).Returns((Tenant?)null);
        tenantRepo
            .GetByCodeAsync("ALAHLY", Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = Guid.NewGuid(),
                    Name = "Al Ahly",
                    Code = "ALAHLY",
                    Kind = TenantKind.Customer,
                    IsActive = isActive,
                    IsSuspended = isSuspended,
                }
            );

        var handler = CreateRegisterCustomerAccountHandler(
            tenantRepo,
            out var customerAccountRepo,
            out var unitOfWork
        );

        var missingResult = await handler.Handle(
            new RegisterCustomerAccountCommand(
                "user1",
                "P@ssw0rd!2026",
                "user1@example.com",
                null,
                "MISSING"
            ),
            CancellationToken.None
        );

        var targetResult = await handler.Handle(
            new RegisterCustomerAccountCommand(
                "user2",
                "P@ssw0rd!2026",
                "user2@example.com",
                null,
                "ALAHLY"
            ),
            CancellationToken.None
        );

        targetResult.IsFailure.Should().BeTrue();
        targetResult.Error.Code.Should().Be(ErrorCodes.InvalidId);
        targetResult.Error.Message.Should().Be(missingResult.Error.Message);
        await customerAccountRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<CustomerAccount>(), Arg.Any<CancellationToken>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterCustomerAccount_TargetingActiveCustomerTenant_Succeeds()
    {
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByCodeAsync("ALAHLY", Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = Guid.NewGuid(),
                    Name = "Al Ahly",
                    Code = "ALAHLY",
                    Kind = TenantKind.Customer,
                    IsActive = true,
                    IsSuspended = false,
                }
            );

        var handler = CreateRegisterCustomerAccountHandler(
            tenantRepo,
            out var customerAccountRepo,
            out var unitOfWork
        );

        var result = await handler.Handle(
            new RegisterCustomerAccountCommand(
                "fan1",
                "P@ssw0rd!2026",
                "fan1@example.com",
                null,
                "ALAHLY"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await customerAccountRepo
            .Received(1)
            .AddAsync(Arg.Any<CustomerAccount>(), Arg.Any<CancellationToken>());
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("scripe")]
    [InlineData("SCRIPE")]
    [InlineData("internal")]
    [InlineData("platform")]
    [InlineData("corp")]
    [InlineData("corporate")]
    [InlineData("official")]
    [InlineData("scripe-app")]
    [InlineData("scripeapp")]
    [InlineData("vip-club")]
    public async Task CheckSubdomainAvailability_WithCustomConfiguredWords_UnionsBuiltInAndConfiguredReservedWords(
        string candidate
    )
    {
        var config = BuildConfiguration("vip-club", "partner-hq");
        var handler = CreateCheckSubdomainHandler(config);

        var result = await handler.Handle(
            new CheckSubdomainAvailabilityQuery(candidate),
            CancellationToken.None
        );

        result.Available.Should().BeFalse();
        result.Reason.Should().Be("reserved");
    }

    [Theory]
    [InlineData("alahly")]
    [InlineData("acme")]
    public async Task CheckSubdomainAvailability_LegitimateCustomerSubdomain_RemainsAvailable(
        string candidate
    )
    {
        var config = BuildConfiguration("vip-club");
        var handler = CreateCheckSubdomainHandler(config);

        var result = await handler.Handle(
            new CheckSubdomainAvailabilityQuery(candidate),
            CancellationToken.None
        );

        result.Available.Should().BeTrue();
        result.Reason.Should().BeNull();
    }

    [Theory]
    [InlineData("scripe")]
    [InlineData("SCRIPE")]
    [InlineData("internal")]
    [InlineData("platform")]
    [InlineData("corp")]
    [InlineData("vip-club")]
    public async Task RegisterTenantSelfService_ReservedSubdomain_RejectsBeforeProvisioning(
        string subdomain
    )
    {
        var config = BuildConfiguration("vip-club");
        var email = "founder@example.com";
        var token = await CreateEmailVerificationTokenAsync(email, config);

        var tenantRepo = Substitute.For<ITenantRepository>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var handler = CreateSelfServiceHandler(config, tenantRepo, unitOfWork);

        var result = await handler.Handle(
            new RegisterTenantSelfServiceCommand(
                EditionId: "enc-ed-1",
                BillingCycle: "monthly",
                Currency: "USD",
                FullName: "Test Owner",
                Email: email,
                Password: "Password@1234",
                AcceptTerms: true,
                MarketingOptIn: false,
                EmailVerificationToken: token,
                WorkspaceName: "Test Workspace",
                Subdomain: subdomain,
                Username: "owner",
                Region: "US",
                DefaultLocale: "en",
                Timezone: "UTC",
                DeviceInfo: null,
                IpAddress: "127.0.0.1",
                CheckoutMode: "checkout"
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        await tenantRepo
            .DidNotReceive()
            .CodeExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await tenantRepo.DidNotReceive().AddAsync(Arg.Any<Tenant>(), Arg.Any<CancellationToken>());
        await unitOfWork
            .DidNotReceive()
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task RegisterTenantSelfService_LegitimateCustomerSubdomain_ProceedsToProvisioning()
    {
        var config = BuildConfiguration("vip-club");
        var email = "founder@alahly.example.com";
        var token = await CreateEmailVerificationTokenAsync(email, config);

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.CodeExistsAsync("ALAHLY", null, Arg.Any<CancellationToken>()).Returns(false);

        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.ArgAt<Func<CancellationToken, Task>>(0)(ci.ArgAt<CancellationToken>(1))
            );

        var handler = CreateSelfServiceHandler(config, tenantRepo, unitOfWork);

        var result = await handler.Handle(
            new RegisterTenantSelfServiceCommand(
                EditionId: "enc-ed-1",
                BillingCycle: "monthly",
                Currency: "USD",
                FullName: "Al Ahly User",
                Email: email,
                Password: "Password@1234",
                AcceptTerms: true,
                MarketingOptIn: false,
                EmailVerificationToken: token,
                WorkspaceName: "Al Ahly SC",
                Subdomain: "alahly",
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
        result.Value.TenantCode.Should().Be("ALAHLY");
        await tenantRepo.Received(1).AddAsync(Arg.Any<Tenant>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("scripe")]
    [InlineData("SCRIPE")]
    [InlineData("internal")]
    [InlineData("platform")]
    [InlineData("corp")]
    [InlineData("corporate")]
    [InlineData("official")]
    [InlineData("vip-club")]
    [InlineData("VIP-CLUB")]
    public async Task CreateTenant_ReservedCodes_RejectedBeforePersistence(string reservedCode)
    {
        var config = BuildConfiguration("vip-club");
        var tenantRepo = Substitute.For<ITenantRepository>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var handler = CreateCreateTenantHandler(tenantRepo, unitOfWork, config);

        var result = await handler.Handle(
            new CreateTenantCommand(
                Name: "Reserved Attempt",
                Code: reservedCode,
                ParentTenantId: null,
                Description: null,
                Address: null,
                UserEmail: "admin@example.com",
                OperationalUsername: null,
                EditionId: "enc-ed-1",
                SubscriptionType: "Monthly",
                Currency: "USD",
                PromotionId: null,
                PromoCode: null
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await tenantRepo
            .DidNotReceive()
            .CodeExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await tenantRepo.DidNotReceive().AddAsync(Arg.Any<Tenant>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("-abc")]
    [InlineData("abc-")]
    [InlineData("a--b")]
    public async Task CheckSubdomainAvailability_AndSelfService_RejectInvalidSubdomainFormat(
        string invalidSubdomain
    )
    {
        var config = BuildConfiguration("vip-club");
        var checkHandler = CreateCheckSubdomainHandler(config);

        var checkResult = await checkHandler.Handle(
            new CheckSubdomainAvailabilityQuery(invalidSubdomain),
            CancellationToken.None
        );

        checkResult.Available.Should().BeFalse();
        checkResult.Reason.Should().Be("invalid_format");

        var email = "founder@example.com";
        var token = await CreateEmailVerificationTokenAsync(email, config);
        var tenantRepo = Substitute.For<ITenantRepository>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var signupHandler = CreateSelfServiceHandler(config, tenantRepo, unitOfWork);

        var signupResult = await signupHandler.Handle(
            new RegisterTenantSelfServiceCommand(
                EditionId: "enc-ed-1",
                BillingCycle: "monthly",
                Currency: "USD",
                FullName: "Test Owner",
                Email: email,
                Password: "Password@1234",
                AcceptTerms: true,
                MarketingOptIn: false,
                EmailVerificationToken: token,
                WorkspaceName: "Invalid Workspace",
                Subdomain: invalidSubdomain,
                Username: "owner",
                Region: "US",
                DefaultLocale: "en",
                Timezone: "UTC",
                DeviceInfo: null,
                IpAddress: "127.0.0.1",
                CheckoutMode: "checkout"
            ),
            CancellationToken.None
        );

        signupResult.IsFailure.Should().BeTrue();
        signupResult.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await tenantRepo
            .DidNotReceive()
            .CodeExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("ALAHLY")]
    [InlineData("ACME")]
    public async Task CreateTenant_LegitimateCustomerCodes_Succeeds(string customerCode)
    {
        var config = BuildConfiguration("vip-club");
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.CodeExistsAsync(customerCode, null, Arg.Any<CancellationToken>()).Returns(false);

        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.ArgAt<Func<CancellationToken, Task>>(0)(ci.ArgAt<CancellationToken>(1))
            );

        var handler = CreateCreateTenantHandler(tenantRepo, unitOfWork, config);

        var result = await handler.Handle(
            new CreateTenantCommand(
                Name: $"{customerCode} Club",
                Code: customerCode,
                ParentTenantId: null,
                Description: null,
                Address: null,
                UserEmail: "admin@customer.example.com",
                OperationalUsername: null,
                EditionId: "enc-ed-1",
                SubscriptionType: "Monthly",
                Currency: "USD",
                PromotionId: null,
                PromoCode: null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await tenantRepo.Received(1).AddAsync(Arg.Any<Tenant>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void ReservedSubdomainLocalizationKeys_ExistInBothEnglishAndArabicResources()
    {
        var resourcesDir = Path.Combine(
            IdentityStructureGateScanner.LocateBackendRoot(),
            "src",
            "Modules",
            "Identity",
            "Identity.Application",
            "Resources"
        );

        foreach (var cultureFile in new[] { "en.json", "ar.json" })
        {
            using var doc = JsonDocument.Parse(
                File.ReadAllText(Path.Combine(resourcesDir, cultureFile))
            );
            var root = doc.RootElement;

            root.TryGetProperty("signup", out var signup).Should().BeTrue();
            signup
                .TryGetProperty("subdomainInvalidFormat", out var invalidFormat)
                .Should()
                .BeTrue();
            string.IsNullOrWhiteSpace(invalidFormat.GetString()).Should().BeFalse();

            signup.TryGetProperty("subdomainReserved", out var reserved).Should().BeTrue();
            reserved.GetString()!.Should().Contain("{subdomain}");

            root.TryGetProperty("tenant", out var tenant).Should().BeTrue();
            tenant.TryGetProperty("reservedCode", out var reservedCode).Should().BeTrue();
            reservedCode.GetString()!.Should().Contain("{code}");
        }
    }

    [Theory]
    [InlineData("SCRIPE")]
    [InlineData(" scripe ")]
    [InlineData("MISSING")]
    [InlineData("INACTIVE")]
    [InlineData("SUSPENDED")]
    public async Task RegisterCustomerAccount_TargetingBlockedOrMissingTenant_DoesNotProbeUsernameOrEmailExistence(
        string tenantCode
    )
    {
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByCodeAsync("SCRIPE", Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = Guid.NewGuid(),
                    Name = InternalTenantConstants.ScripeTenantName,
                    Code = InternalTenantConstants.ScripeTenantCode,
                    Kind = TenantKind.Internal,
                    IsActive = true,
                    IsSuspended = false,
                }
            );
        tenantRepo
            .GetByCodeAsync("scripe", Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = Guid.NewGuid(),
                    Name = InternalTenantConstants.ScripeTenantName,
                    Code = InternalTenantConstants.ScripeTenantCode,
                    Kind = TenantKind.Internal,
                    IsActive = true,
                    IsSuspended = false,
                }
            );
        tenantRepo
            .GetByCodeAsync("INACTIVE", Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = Guid.NewGuid(),
                    Name = "Inactive Club",
                    Code = "INACTIVE",
                    Kind = TenantKind.Customer,
                    IsActive = false,
                    IsSuspended = false,
                }
            );
        tenantRepo
            .GetByCodeAsync("SUSPENDED", Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = Guid.NewGuid(),
                    Name = "Suspended Club",
                    Code = "SUSPENDED",
                    Kind = TenantKind.Customer,
                    IsActive = true,
                    IsSuspended = true,
                }
            );

        var handler = CreateRegisterCustomerAccountHandler(
            tenantRepo,
            out var customerAccountRepo,
            out var unitOfWork
        );
        customerAccountRepo
            .UsernameExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(true);
        customerAccountRepo
            .EmailExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await handler.Handle(
            new RegisterCustomerAccountCommand(
                "existing-user",
                "P@ssw0rd!2026",
                "existing@example.com",
                null,
                tenantCode
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await customerAccountRepo
            .DidNotReceive()
            .UsernameExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await customerAccountRepo
            .DidNotReceive()
            .EmailExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("ｓｃｒｉｐｅ")]
    [InlineData("ＳＣＲＩＰＥ")]
    [InlineData(" ｓｃｒｉｐｅ ")]
    [InlineData(" scripe ")]
    [InlineData("  SCRIPE  ")]
    [InlineData("ａｄｍｉｎ")]
    [InlineData("ｖｉｐ－ｃｌｕｂ")]
    public async Task AllTenantEntryPoints_RejectUnicodeNfkcAndWhitespacePaddedReservedSubdomains(
        string candidate
    )
    {
        var config = BuildConfiguration("vip-club");

        var checkHandler = CreateCheckSubdomainHandler(config);
        var checkResult = await checkHandler.Handle(
            new CheckSubdomainAvailabilityQuery(candidate),
            CancellationToken.None
        );
        checkResult.Available.Should().BeFalse();
        checkResult.Reason.Should().Be("reserved");

        var email = "founder@example.com";
        var token = await CreateEmailVerificationTokenAsync(email, config);
        var signupTenantRepo = Substitute.For<ITenantRepository>();
        var signupUow = Substitute.For<IIdentityUnitOfWork>();
        var signupHandler = CreateSelfServiceHandler(config, signupTenantRepo, signupUow);

        var signupResult = await signupHandler.Handle(
            new RegisterTenantSelfServiceCommand(
                EditionId: "enc-ed-1",
                BillingCycle: "monthly",
                Currency: "USD",
                FullName: "Test Owner",
                Email: email,
                Password: "Password@1234",
                AcceptTerms: true,
                MarketingOptIn: false,
                EmailVerificationToken: token,
                WorkspaceName: "Test Workspace",
                Subdomain: candidate,
                Username: "owner",
                Region: "US",
                DefaultLocale: "en",
                Timezone: "UTC",
                DeviceInfo: null,
                IpAddress: "127.0.0.1",
                CheckoutMode: "checkout"
            ),
            CancellationToken.None
        );

        signupResult.IsFailure.Should().BeTrue();
        signupResult.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await signupTenantRepo
            .DidNotReceive()
            .CodeExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());

        var createTenantRepo = Substitute.For<ITenantRepository>();
        var createUow = Substitute.For<IIdentityUnitOfWork>();
        var createHandler = CreateCreateTenantHandler(createTenantRepo, createUow, config);

        var createResult = await createHandler.Handle(
            new CreateTenantCommand(
                Name: "Unicode Spoof Attempt",
                Code: candidate,
                ParentTenantId: null,
                Description: null,
                Address: null,
                UserEmail: "admin@example.com",
                OperationalUsername: null,
                EditionId: "enc-ed-1",
                SubscriptionType: "Monthly",
                Currency: "USD",
                PromotionId: null,
                PromoCode: null
            ),
            CancellationToken.None
        );

        createResult.IsFailure.Should().BeTrue();
        createResult.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await createTenantRepo
            .DidNotReceive()
            .CodeExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await createTenantRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<Tenant>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("-abc")]
    [InlineData("abc-")]
    [InlineData("a--b")]
    [InlineData("scripe_hq")]
    [InlineData("SCRIPE\u200B")]
    [InlineData("ｓｃｒｉｐｅ\u200B")]
    public async Task CreateTenant_InvalidSubdomainFormats_RejectedBeforePersistence(
        string invalidCode
    )
    {
        var config = BuildConfiguration("vip-club");
        var tenantRepo = Substitute.For<ITenantRepository>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var handler = CreateCreateTenantHandler(tenantRepo, unitOfWork, config);

        var result = await handler.Handle(
            new CreateTenantCommand(
                Name: "Invalid Code Attempt",
                Code: invalidCode,
                ParentTenantId: null,
                Description: null,
                Address: null,
                UserEmail: "admin@example.com",
                OperationalUsername: null,
                EditionId: "enc-ed-1",
                SubscriptionType: "Monthly",
                Currency: "USD",
                PromotionId: null,
                PromoCode: null
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await tenantRepo
            .DidNotReceive()
            .CodeExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await tenantRepo.DidNotReceive().AddAsync(Arg.Any<Tenant>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterTenantSelfService_ExistingTenantDomain_RejectsBeforeProvisioning()
    {
        var config = BuildConfiguration("vip-club");
        var email = "founder@example.com";
        var token = await CreateEmailVerificationTokenAsync(email, config);

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.CodeExistsAsync("NEWCLUB", null, Arg.Any<CancellationToken>()).Returns(false);

        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .DomainExistsAsync("newclub.scripe.org", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var handler = CreateSelfServiceHandler(config, tenantRepo, unitOfWork, domainRepo);

        var result = await handler.Handle(
            new RegisterTenantSelfServiceCommand(
                EditionId: "enc-ed-1",
                BillingCycle: "monthly",
                Currency: "USD",
                FullName: "Test Owner",
                Email: email,
                Password: "Password@1234",
                AcceptTerms: true,
                MarketingOptIn: false,
                EmailVerificationToken: token,
                WorkspaceName: "New Club",
                Subdomain: "newclub",
                Username: "owner",
                Region: "US",
                DefaultLocale: "en",
                Timezone: "UTC",
                DeviceInfo: null,
                IpAddress: "127.0.0.1",
                CheckoutMode: "checkout"
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await tenantRepo.DidNotReceive().AddAsync(Arg.Any<Tenant>(), Arg.Any<CancellationToken>());
        await unitOfWork
            .DidNotReceive()
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task CreateTenant_DirectSignup39CharCode_Succeeds()
    {
        var directSignupCode = $"signup-{Guid.NewGuid():N}";
        directSignupCode.Length.Should().Be(39);

        var config = BuildConfiguration("vip-club");
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .CodeExistsAsync(
                directSignupCode.ToUpperInvariant(),
                null,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        unitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.ArgAt<Func<CancellationToken, Task>>(0)(ci.ArgAt<CancellationToken>(1))
            );

        var handler = CreateCreateTenantHandler(tenantRepo, unitOfWork, config);

        var result = await handler.Handle(
            new CreateTenantCommand(
                Name: "Direct Signup Club",
                Code: directSignupCode,
                ParentTenantId: null,
                Description: null,
                Address: null,
                UserEmail: "owner@directsignup.example.com",
                OperationalUsername: null,
                EditionId: "enc-ed-1",
                SubscriptionType: "Monthly",
                Currency: "USD",
                PromotionId: null,
                PromoCode: null
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await tenantRepo.Received(1).AddAsync(Arg.Any<Tenant>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateTenant_RejectsOver63Chars_WhileSelfServiceAndCheckSubdomainRejectOver30Chars()
    {
        var config = BuildConfiguration("vip-club");

        var code31 = new string('a', 31);
        var checkHandler = CreateCheckSubdomainHandler(config);
        var checkResult = await checkHandler.Handle(
            new CheckSubdomainAvailabilityQuery(code31),
            CancellationToken.None
        );
        checkResult.Available.Should().BeFalse();
        checkResult.Reason.Should().Be("invalid_format");

        var email = "founder@example.com";
        var token = await CreateEmailVerificationTokenAsync(email, config);
        var signupTenantRepo = Substitute.For<ITenantRepository>();
        var signupUow = Substitute.For<IIdentityUnitOfWork>();
        var signupHandler = CreateSelfServiceHandler(config, signupTenantRepo, signupUow);

        var signupResult = await signupHandler.Handle(
            new RegisterTenantSelfServiceCommand(
                EditionId: "enc-ed-1",
                BillingCycle: "monthly",
                Currency: "USD",
                FullName: "Test Owner",
                Email: email,
                Password: "Password@1234",
                AcceptTerms: true,
                MarketingOptIn: false,
                EmailVerificationToken: token,
                WorkspaceName: "Over30 Workspace",
                Subdomain: code31,
                Username: "owner",
                Region: "US",
                DefaultLocale: "en",
                Timezone: "UTC",
                DeviceInfo: null,
                IpAddress: "127.0.0.1",
                CheckoutMode: "checkout"
            ),
            CancellationToken.None
        );

        signupResult.IsFailure.Should().BeTrue();
        signupResult.Error.Code.Should().Be(ErrorCodes.InvalidFormat);

        var code64 = new string('a', 64);
        var createTenantRepo = Substitute.For<ITenantRepository>();
        var createUow = Substitute.For<IIdentityUnitOfWork>();
        var createHandler = CreateCreateTenantHandler(createTenantRepo, createUow, config);

        var createResult = await createHandler.Handle(
            new CreateTenantCommand(
                Name: "Too Long Code",
                Code: code64,
                ParentTenantId: null,
                Description: null,
                Address: null,
                UserEmail: "admin@example.com",
                OperationalUsername: null,
                EditionId: "enc-ed-1",
                SubscriptionType: "Monthly",
                Currency: "USD",
                PromotionId: null,
                PromoCode: null
            ),
            CancellationToken.None
        );

        createResult.IsFailure.Should().BeTrue();
        createResult.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await createTenantRepo
            .DidNotReceive()
            .CodeExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await createTenantRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<Tenant>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateTenant_ExistingTenantDomain_RejectsBeforeTransaction()
    {
        var config = BuildConfiguration("vip-club");
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.CodeExistsAsync("NEWCLUB", null, Arg.Any<CancellationToken>()).Returns(false);

        var domainRepo = Substitute.For<ITenantDomainRepository>();
        domainRepo
            .DomainExistsAsync("newclub.scripe.org", Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var handler = CreateCreateTenantHandler(tenantRepo, unitOfWork, config, domainRepo);

        var result = await handler.Handle(
            new CreateTenantCommand(
                Name: "New Club",
                Code: "newclub",
                ParentTenantId: null,
                Description: null,
                Address: null,
                UserEmail: "admin@newclub.example.com",
                OperationalUsername: null,
                EditionId: "enc-ed-1",
                SubscriptionType: "Monthly",
                Currency: "USD",
                PromotionId: null,
                PromoCode: null
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await tenantRepo.DidNotReceive().AddAsync(Arg.Any<Tenant>(), Arg.Any<CancellationToken>());
        await unitOfWork
            .DidNotReceive()
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task>>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Theory]
    [InlineData("ab", ErrorCodes.InvalidFormat)]
    [InlineData("ｓｃｒｉｐｅ", ErrorCodes.ValidationFailed)]
    public async Task CreateTenant_InvalidOrReservedCode_RejectsBeforeParentHierarchyDbQueries(
        string code,
        string expectedErrorCode
    )
    {
        var config = BuildConfiguration("vip-club");
        var parentId = Guid.NewGuid();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc-parent").Returns(parentId);

        var tenantRepo = Substitute.For<ITenantRepository>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var handler = CreateCreateTenantHandler(
            tenantRepo,
            unitOfWork,
            config,
            idEncryptionOverride: idEncryption
        );

        var result = await handler.Handle(
            new CreateTenantCommand(
                Name: "Early Reject Attempt",
                Code: code,
                ParentTenantId: "enc-parent",
                Description: null,
                Address: null,
                UserEmail: "admin@example.com",
                OperationalUsername: null,
                EditionId: "enc-ed-1",
                SubscriptionType: "Monthly",
                Currency: "USD",
                PromotionId: null,
                PromoCode: null
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(expectedErrorCode);
        await tenantRepo
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await tenantRepo
            .DidNotReceive()
            .CodeExistsAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }
}
