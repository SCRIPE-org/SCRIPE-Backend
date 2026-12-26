using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Settings;
using Core.Domain.Abstractions;
using Core.Domain.Enums;
using Core.Domain.Events;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Application.Commands.Signup;
using Identity.Application.DTOs.Auth;
using Identity.Application.EventHandlers;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

/// <summary>
/// Regression tests verifying in-scope audit persistence, durable <see cref="IEmailQueue"/> onboarding dispatch,
/// and tenant-aware OTP expiry placeholders across self-service signup and account verification handlers.
/// </summary>
public sealed class OnboardingEmailQueueAndVerificationTests
{
    private const string SignupJwtSecret = "test-signup-jwt-secret-key-at-least-32-chars!";

    [Theory]
    [InlineData("free", "tenant.self_service_created", true)]
    [InlineData("checkout", "tenant.self_service_phase1_complete", false)]
    public async Task RegisterTenantSelfService_AwaitsAuditAndQueuesWelcomeEmailOnFreeMode(
        string checkoutMode,
        string expectedAuditEvent,
        bool expectWelcomeEmail
    )
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?> { ["Jwt:Secret"] = SignupJwtSecret }
            )
            .Build();

        const string email = "founder@zamalek.example.com";
        var otpService = Substitute.For<IOtpService>();
        otpService
            .VerifyOtpAsync(
                email,
                "123456",
                OtpPurpose.SignupEmailVerification,
                Arg.Any<CancellationToken>()
            )
            .Returns(new OtpVerificationResult(true));

        var verificationToken = (
            await new VerifySignupOtpCommandHandler(
                otpService,
                configuration,
                NullLogger<VerifySignupOtpCommandHandler>.Instance
            ).Handle(new VerifySignupOtpCommand(email, "123456"), CancellationToken.None)
        )
            .Value
            .VerificationToken!;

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

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt(Arg.Any<string>()).Returns(Guid.NewGuid());
        idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");

        var passwordValidator = Substitute.For<ITenantPasswordValidator>();
        passwordValidator
            .ValidateAsync(
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<PasswordValidationContext?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());

        var cache = Substitute.For<ICacheService>();
        cache
            .TryAddAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var auditCompleted = false;
        var auditService = Substitute.For<IAuditService>();
        auditService
            .LogSecurityEventAsync(
                expectedAuditEvent,
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(async _ =>
            {
                await Task.Yield();
                auditCompleted = true;
            });

        EmailMessage? queuedEmail = null;
        var emailQueue = Substitute.For<IEmailQueue>();
        emailQueue
            .QueueEmailAsync(
                Arg.Do<EmailMessage>(m => queuedEmail = m),
                Arg.Any<CancellationToken>()
            )
            .Returns(ValueTask.CompletedTask);

        var urlResolver = Substitute.For<ITenantUrlResolver>();
        urlResolver
            .GetLoginUrlAsync(Arg.Any<Guid>(), "ZAMALEK", Arg.Any<CancellationToken>())
            .Returns("https://zamalek.scripe.org/login");

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        global::Identity.Domain.Entities.User? provisionedAdmin = null;
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .AddAsync(
                Arg.Do<global::Identity.Domain.Entities.User>(a => provisionedAdmin = a),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => Task.FromResult(ci.Arg<global::Identity.Domain.Entities.User>()));
        adminRepo
            .GetWithRolesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_ => provisionedAdmin);

        var adminSecurityService = Substitute.For<IUserSecurityService>();
        adminSecurityService
            .ExtractTokenData(Arg.Any<global::Identity.Domain.Entities.User>())
            .Returns(new TokenGenerationModel([], [], null, null, [], [], false));

        var jwtService = Substitute.For<IJwtService>();
        jwtService
            .GenerateAdminToken(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<string?>(),
                Arg.Any<bool>()
            )
            .Returns("access-token");
        jwtService.GenerateRefreshToken().Returns("refresh-token");

        var handler = new RegisterTenantSelfServiceCommandHandler(
            tenantRepo,
            Substitute.For<IRoleRepository>(),
            adminRepo,
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<ISignupSessionRepository>(),
            jwtService,
            Substitute.For<IPasswordHasher>(),
            passwordValidator,
            Substitute.For<IPasswordMutationService>(),
            unitOfWork,
            adminSecurityService,
            Substitute.For<IAdminPermissionCache>(),
            idEncryption,
            Substitute.For<IEmailSender>(),
            auditService,
            configuration,
            localizer,
            Substitute.For<IMapper>(),
            NullLogger<RegisterTenantSelfServiceCommandHandler>.Instance,
            Microsoft.Extensions.Options.Options.Create(
                new TenancySettings { PlatformDomain = "scripe.org" }
            ),
            cache,
            Substitute.For<ITenantDomainRepository>(),
            emailQueue: emailQueue,
            urlResolver: urlResolver
        );

        var result = await handler.Handle(
            new RegisterTenantSelfServiceCommand(
                "enc-ed-1",
                "monthly",
                "USD",
                "Hassan Shehata",
                email,
                "Password@1234",
                true,
                false,
                verificationToken,
                "Zamalek SC",
                "zamalek",
                "owner",
                "EG",
                "en",
                "Africa/Cairo",
                null,
                null,
                CheckoutMode: checkoutMode
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        auditCompleted.Should().BeTrue();
        if (expectWelcomeEmail)
        {
            queuedEmail.Should().NotBeNull();
            queuedEmail!.TemplateName.Should().Be("WelcomeSelfService");
            queuedEmail.SenderRole.Should().Be(EmailSenderRole.Support);
            queuedEmail.TemplateData!["LoginUrl"].Should().Be("https://zamalek.scripe.org/login");
        }
        else
        {
            queuedEmail.Should().BeNull();
        }
    }

    [Fact]
    public async Task SignupCheckoutCompleted_ResolvesTenantInScopeAndEnqueuesBillingEmail()
    {
        var tenantId = Guid.NewGuid();
        var session = SignupSession.Create(
            sessionRef: "ref.sig",
            tenantId: tenantId,
            email: "owner@ahly.test",
            status: SignupSessionStatus.AwaitingPayment,
            activeCheckoutSessionId: "cs_test_123"
        );

        var sessions = Substitute.For<ISignupSessionRepository>();
        sessions
            .GetByCheckoutSessionIdAsync("cs_test_123", Arg.Any<CancellationToken>())
            .Returns(session);

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Al-Ahly SC",
                    Code = "AHLY",
                }
            );

        var urlResolver = Substitute.For<ITenantUrlResolver>();
        urlResolver
            .GetLoginUrlAsync(tenantId, "AHLY", Arg.Any<CancellationToken>())
            .Returns("https://ahly.scripe.org/login");

        EmailMessage? queuedEmail = null;
        var emailQueue = Substitute.For<IEmailQueue>();
        emailQueue
            .QueueEmailAsync(
                Arg.Do<EmailMessage>(m => queuedEmail = m),
                Arg.Any<CancellationToken>()
            )
            .Returns(ValueTask.CompletedTask);

        var handler = new SignupCheckoutCompletedEventHandler(
            sessions,
            tenantRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IEmailSender>(),
            Microsoft.Extensions.Options.Options.Create(
                new TenancySettings { PlatformDomain = "scripe.org" }
            ),
            Microsoft.Extensions.Options.Options.Create(
                new SignupSettings { FrontendBaseUrl = "https://app.scripe.org" }
            ),
            NullLogger<SignupCheckoutCompletedEventHandler>.Instance,
            emailQueue,
            urlResolver
        );

        var trialEnd = new DateTime(2027, 1, 15, 0, 0, 0, DateTimeKind.Utc);
        await handler.Handle(
            new SignupCheckoutCompletedEvent(
                tenantId,
                "cs_test_123",
                "sub_123",
                "cus_123",
                true,
                trialEnd
            ),
            CancellationToken.None
        );

        session.Status.Should().Be(SignupSessionStatus.Active);
        queuedEmail.Should().NotBeNull();
        queuedEmail!.TemplateName.Should().Be("SignupCheckoutCompleted");
        queuedEmail.SenderRole.Should().Be(EmailSenderRole.Billing);
        queuedEmail.TemplateData!["LoginUrl"].Should().Be("https://ahly.scripe.org/login");
        queuedEmail
            .TemplateData["FinalizeUrl"]
            .Should()
            .Be("https://app.scripe.org/signup/finalize?ref=ref.sig");
        queuedEmail.TemplateData["TrialEndsOn"].Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task SignupAndDossierOtpHandlers_PassPolicyOtpExpirationMinutesInTemplateData()
    {
        var otpService = Substitute.For<IOtpService>();
        otpService
            .CanSendOtpAsync(Arg.Any<string>(), Arg.Any<OtpPurpose>(), Arg.Any<CancellationToken>())
            .Returns(new OtpSendCheckResult(true));
        otpService
            .GenerateOtpAsync(
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<OtpPurpose>(),
                Arg.Any<CancellationToken>()
            )
            .Returns("654321");

        IDictionary<string, string>? signupData = null;
        IDictionary<string, string>? dossierData = null;
        var sender = Substitute.For<IEmailSender>();
        sender.ForRole(EmailSenderRole.Auth).Returns(sender);
        sender
            .When(s =>
                s.SendTemplatedEmailAsync(
                    Arg.Any<string>(),
                    "SignupVerification",
                    Arg.Any<IDictionary<string, string>>(),
                    Arg.Any<CancellationToken>()
                )
            )
            .Do(ci => signupData = ci.ArgAt<IDictionary<string, string>>(2));
        sender
            .When(s =>
                s.SendTemplatedEmailAsync(
                    Arg.Any<string>(),
                    "EmailVerification",
                    Arg.Any<IDictionary<string, string>>(),
                    Arg.Any<CancellationToken>()
                )
            )
            .Do(ci => dossierData = ci.ArgAt<IDictionary<string, string>>(2));

        var tenantId = Guid.NewGuid();
        var policyService = Substitute.For<ISecurityPolicyService>();
        policyService
            .GetEffectivePolicyAsync(null, Arg.Any<CancellationToken>())
            .Returns(BuildPolicy(null, 14));
        policyService
            .GetEffectivePolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(BuildPolicy(tenantId, 19));

        await new SendSignupOtpCommandHandler(
            otpService,
            sender,
            NullLogger<SendSignupOtpCommandHandler>.Instance,
            policyService
        ).Handle(new SendSignupOtpCommand("new@scripe.test"), CancellationToken.None);

        var adminId = Guid.NewGuid();
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetByIdTrackedIgnoreFiltersAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = adminId,
                    TenantId = tenantId,
                    Username = "ahly_admin",
                    Email = "admin@ahly.test",
                    IsActive = true,
                }
            );

        await new SendAccountDossierVerificationCommandHandler(
            adminRepo,
            otpService,
            sender,
            Substitute.For<ILocalizer>(),
            NullLogger<SendAccountDossierVerificationCommandHandler>.Instance,
            securityPolicyService: policyService
        ).Handle(
            new SendAccountDossierVerificationCommand(adminId, null, "username"),
            CancellationToken.None
        );

        signupData!["ExpiresInMinutes"].Should().Be("14");
        dossierData!["ExpiresInMinutes"].Should().Be("19");
    }

    private static EffectiveSecurityPolicyDto BuildPolicy(Guid? tenantId, int otpMinutes) =>
        new(
            tenantId,
            new PasswordPolicyDto(8, 128, true, false, true, false, null, 5, true),
            new LockoutPolicyDto(5, 15),
            new MfaPolicyDto(false),
            new SessionPolicyDto(30, 7, 60, null),
            new VerificationPolicyDto(otpMinutes, 10, 3, 30, 5, 60)
        );
}
