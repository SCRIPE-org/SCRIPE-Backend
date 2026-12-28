using System.Text.RegularExpressions;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Services;
using Identity.Infrastructure.Settings;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Multi-tenant SQLite persistence tests verifying customer account email/phone verification and password
/// recovery isolate Tenant A vs Tenant B accounts, enforce principal/tenant health, and mutate
/// tracked entities cleanly without navigation concurrency conflicts.
/// </summary>
public sealed class CustomerAccountMultiTenantVerificationAndRecoveryTests
{
    private static SqlServerIdentityDbContext CreateDb(
        SqliteConnection conn,
        ICurrentUser currentUser
    )
    {
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;
        return new SqlServerIdentityDbContext(
            options,
            new DatabaseOptions { Provider = "SqlServer" },
            currentUser
        );
    }

    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        return l;
    }

    private static ISecurityPolicyService CreatePolicyService()
    {
        var svc = Substitute.For<ISecurityPolicyService>();
        svc.GetEffectivePolicyAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(ci => new EffectiveSecurityPolicyDto(
                ci.Arg<Guid?>(),
                new PasswordPolicyDto(8, 128, true, false, true, false, null, 3, false),
                new LockoutPolicyDto(5, 15),
                new MfaPolicyDto(false),
                new SessionPolicyDto(30, 7, 60, null),
                new VerificationPolicyDto(10, 15, 5, 15, 5, 30)
            ));
        svc.GetPasswordPolicyAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new PasswordPolicyDto(8, 128, true, false, true, false, null, 3, false));
        return svc;
    }

    private static Microsoft.Extensions.Options.IOptions<VerificationSettings> CreateVerificationOptions() =>
        Microsoft.Extensions.Options.Options.Create(
            new VerificationSettings
            {
                VerifierKey = "test-otp-verifier-key-with-at-least-32-characters",
                ExpirationMinutes = 10,
                MaxResendAttempts = 5,
                ResendCooldownMinutes = 15,
                ResendWindowMinutes = 30,
                MaxVerificationAttempts = 5,
            }
        );

    [Fact]
    public async Task MultiTenantVerification_WhenTenantAVerified_ShouldVerifyTenantBWithoutMutatingTenantA()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var userAId = Guid.NewGuid();
        var userBId = Guid.NewGuid();
        const string email = "athlete@shared.test";
        const string phone = "+201055500001";

        var seedUser = Substitute.For<ICurrentUser>();
        await using (var seedDb = CreateDb(conn, seedUser))
        {
            await seedDb.Database.EnsureCreatedAsync();
            await seedDb.Database.ExecuteSqlRawAsync(
                "DROP INDEX IF EXISTS \"IX_CustomerAccounts_Email\";"
            );
            seedDb.Tenants.AddRange(
                new Tenant
                {
                    Id = tenantA,
                    Name = "Alpha Club",
                    Code = "alpha",
                    IsActive = true,
                },
                new Tenant
                {
                    Id = tenantB,
                    Name = "Beta Club",
                    Code = "beta",
                    IsActive = true,
                }
            );
            seedDb.CustomerAccounts.AddRange(
                new CustomerAccount
                {
                    Id = userAId,
                    TenantId = tenantA,
                    Username = "athlete_alpha",
                    Email = email,
                    PhoneNumber = phone,
                    PasswordHash = "hash-a",
                    IsActive = true,
                    IsAccountActivated = true,
                    IsEmailVerified = true,
                    IsPhoneVerified = true,
                    CreatedAt = DateTime.UtcNow.AddDays(-5),
                },
                new CustomerAccount
                {
                    Id = userBId,
                    TenantId = tenantB,
                    Username = "athlete_beta",
                    Email = email,
                    PhoneNumber = phone,
                    PasswordHash = "hash-b",
                    IsActive = true,
                    IsAccountActivated = true,
                    IsEmailVerified = false,
                    IsPhoneVerified = false,
                    CreatedAt = DateTime.UtcNow.AddDays(-1),
                }
            );
            await seedDb.SaveChangesAsync();
        }

        var sentEmailCodes = new List<string>();
        var emailSender = Substitute.For<IEmailSender>();
        var authEmailSender = Substitute.For<IEmailSender>();
        emailSender.ForRole(EmailSenderRole.Auth).Returns(authEmailSender);
        authEmailSender
            .When(s =>
                s.SendTemplatedEmailAsync(
                    email,
                    "EmailVerification",
                    Arg.Any<IDictionary<string, string>>(),
                    Arg.Any<CancellationToken>()
                )
            )
            .Do(ci => sentEmailCodes.Add(ci.Arg<IDictionary<string, string>>()["Code"]));

        var sentSms = new List<string>();
        var smsSender = Substitute.For<ISmsSender>();
        smsSender
            .SendSmsAsync(phone, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                sentSms.Add(ci.ArgAt<string>(1));
                return Task.CompletedTask;
            });

        var tenantBCurrentUser = Substitute.For<ICurrentUser>();
        tenantBCurrentUser.TenantId.Returns(tenantB);
        var localizer = CreateLocalizer();
        var policySvc = CreatePolicyService();
        var verifyOpts = CreateVerificationOptions();

        await using (var db = CreateDb(conn, tenantBCurrentUser))
        {
            var otp = new OtpService(
                new OtpCodeRepository(db),
                new IdentityUnitOfWork(db),
                verifyOpts
            );
            var customerAccountRepo = new CustomerAccountRepository(db);
            var uow = new IdentityUnitOfWork(db);

            await new SendEmailVerificationCommandHandler(
                otp,
                emailSender,
                customerAccountRepo,
                localizer,
                policySvc,
                currentUser: tenantBCurrentUser
            ).Handle(new SendEmailVerificationCommand(email), CancellationToken.None);

            sentEmailCodes.Count.Should().Be(1);
            var verifyEmailRes = await new VerifyEmailCommandHandler(
                otp,
                customerAccountRepo,
                uow,
                localizer,
                currentUser: tenantBCurrentUser
            ).Handle(new VerifyEmailCommand(email, sentEmailCodes[0]), CancellationToken.None);
            verifyEmailRes.IsSuccess.Should().BeTrue();

            await new SendPhoneVerificationCommandHandler(
                otp,
                smsSender,
                customerAccountRepo,
                localizer,
                policySvc,
                currentUser: tenantBCurrentUser
            ).Handle(new SendPhoneVerificationCommand(phone), CancellationToken.None);

            sentSms.Count.Should().Be(1);
            var smsCode = Regex.Match(sentSms[0], @"\b(\d{6})\b").Groups[1].Value;
            var verifyPhoneRes = await new VerifyPhoneCommandHandler(
                otp,
                customerAccountRepo,
                uow,
                localizer,
                currentUser: tenantBCurrentUser
            ).Handle(new VerifyPhoneCommand(phone, smsCode), CancellationToken.None);
            verifyPhoneRes.IsSuccess.Should().BeTrue();
        }

        await using (var verifyDb = CreateDb(conn, seedUser))
        {
            var customerAccountA = await verifyDb
                .CustomerAccounts.IgnoreQueryFilters()
                .SingleAsync(u => u.Id == userAId);
            var customerAccountB = await verifyDb
                .CustomerAccounts.IgnoreQueryFilters()
                .SingleAsync(u => u.Id == userBId);
            customerAccountA.PasswordHash.Should().Be("hash-a");
            customerAccountB.IsEmailVerified.Should().BeTrue();
            customerAccountB.IsPhoneVerified.Should().BeTrue();
        }
    }

    [Fact]
    public async Task MultiTenantPasswordReset_ShouldMutateOnlyActiveTenantCustomerAccount_AndFailClosedOnSuspendedOrInvalidScope()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var tenantSuspended = Guid.NewGuid();
        var userAId = Guid.NewGuid();
        var userBId = Guid.NewGuid();
        var userSuspendedId = Guid.NewGuid();
        const string email = "recover@shared.test";

        var anonUser = Substitute.For<ICurrentUser>();
        await using (var seedDb = CreateDb(conn, anonUser))
        {
            await seedDb.Database.EnsureCreatedAsync();
            await seedDb.Database.ExecuteSqlRawAsync(
                "DROP INDEX IF EXISTS \"IX_CustomerAccounts_Email\";"
            );
            seedDb.Tenants.AddRange(
                new Tenant
                {
                    Id = tenantA,
                    Name = "Alpha",
                    Code = "alpha",
                    IsActive = true,
                },
                new Tenant
                {
                    Id = tenantB,
                    Name = "Beta",
                    Code = "beta",
                    IsActive = true,
                },
                new Tenant
                {
                    Id = tenantSuspended,
                    Name = "Gamma",
                    Code = "gamma",
                    IsActive = true,
                    IsSuspended = true,
                }
            );
            seedDb.CustomerAccounts.AddRange(
                new CustomerAccount
                {
                    Id = userAId,
                    TenantId = tenantA,
                    Username = "u_a",
                    Email = email,
                    PasswordHash = "hash-tenant-a",
                    IsActive = true,
                    IsAccountActivated = true,
                    CreatedAt = DateTime.UtcNow.AddDays(-10),
                },
                new CustomerAccount
                {
                    Id = userBId,
                    TenantId = tenantB,
                    Username = "u_b",
                    Email = email,
                    PasswordHash = "hash-tenant-b",
                    IsActive = true,
                    IsAccountActivated = true,
                    CreatedAt = DateTime.UtcNow.AddDays(-1),
                },
                new CustomerAccount
                {
                    Id = userSuspendedId,
                    TenantId = tenantSuspended,
                    Username = "u_c",
                    Email = email,
                    PasswordHash = "hash-tenant-c",
                    IsActive = true,
                    IsAccountActivated = true,
                    CreatedAt = DateTime.UtcNow,
                }
            );
            await seedDb.SaveChangesAsync();
        }

        var resetCodes = new List<string>();
        var emailSender = Substitute.For<IEmailSender>();
        var authEmailSender = Substitute.For<IEmailSender>();
        emailSender.ForRole(EmailSenderRole.Auth).Returns(authEmailSender);
        authEmailSender
            .When(s =>
                s.SendTemplatedEmailAsync(
                    email,
                    "PasswordReset",
                    Arg.Any<IDictionary<string, string>>(),
                    Arg.Any<CancellationToken>()
                )
            )
            .Do(ci => resetCodes.Add(ci.Arg<IDictionary<string, string>>()["Code"]));

        var tenantBCurrentUser = Substitute.For<ICurrentUser>();
        tenantBCurrentUser.TenantId.Returns(tenantB);
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("bad-enc").Returns((Guid?)null);

        var localizer = CreateLocalizer();
        var policySvc = CreatePolicyService();
        var verifyOpts = CreateVerificationOptions();
        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Hash("NewBetaPass@123").Returns("updated-hash-tenant-b");
        var validator = Substitute.For<ITenantPasswordValidator>();
        validator
            .ValidateAsync(
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<PasswordValidationContext?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());

        await using (var db = CreateDb(conn, tenantBCurrentUser))
        {
            var otp = new OtpService(
                new OtpCodeRepository(db),
                new IdentityUnitOfWork(db),
                verifyOpts
            );
            var customerAccountRepo = new CustomerAccountRepository(db);
            var uow = new IdentityUnitOfWork(db);
            var mutationSvc = new PasswordMutationService(
                hasher,
                validator,
                policySvc,
                Substitute.For<IPasswordHistoryRepository>(),
                Substitute.For<IUserRepository>(),
                customerAccountRepo,
                Substitute.For<IRefreshTokenRepository>(),
                uow,
                Substitute.For<IAccountRevocationCache>(),
                Substitute.For<IAuditHubSubscriptionRegistry>(),
                Substitute.For<IAuditService>(),
                emailSender,
                tenantBCurrentUser,
                localizer,
                NullLogger<PasswordMutationService>.Instance
            );

            await new RequestPasswordResetCommandHandler(
                otp,
                emailSender,
                customerAccountRepo,
                policySvc,
                NullLogger<RequestPasswordResetCommandHandler>.Instance,
                tenantBCurrentUser,
                idEncryption
            ).Handle(new RequestPasswordResetCommand(email), CancellationToken.None);

            resetCodes.Count.Should().Be(1);

            var badScopeRes = await new ResetPasswordWithOtpCommandHandler(
                otp,
                customerAccountRepo,
                mutationSvc,
                uow,
                localizer,
                tenantBCurrentUser,
                idEncryption
            ).Handle(
                new ResetPasswordWithOtpCommand(
                    email,
                    resetCodes[0],
                    "NewBetaPass@123",
                    TenantId: "bad-enc"
                ),
                CancellationToken.None
            );
            badScopeRes.IsFailure.Should().BeTrue();

            var suspendedUser = Substitute.For<ICurrentUser>();
            suspendedUser.TenantId.Returns(tenantSuspended);
            var suspendedRes = await new ResetPasswordWithOtpCommandHandler(
                otp,
                customerAccountRepo,
                mutationSvc,
                uow,
                localizer,
                suspendedUser,
                idEncryption
            ).Handle(
                new ResetPasswordWithOtpCommand(email, resetCodes[0], "NewBetaPass@123"),
                CancellationToken.None
            );
            suspendedRes.IsFailure.Should().BeTrue();

            var okRes = await new ResetPasswordWithOtpCommandHandler(
                otp,
                customerAccountRepo,
                mutationSvc,
                uow,
                localizer,
                tenantBCurrentUser,
                idEncryption
            ).Handle(
                new ResetPasswordWithOtpCommand(email, resetCodes[0], "NewBetaPass@123"),
                CancellationToken.None
            );
            okRes.IsSuccess.Should().BeTrue();
        }

        await using (var checkDb = CreateDb(conn, anonUser))
        {
            var customerAccountA = await checkDb
                .CustomerAccounts.IgnoreQueryFilters()
                .SingleAsync(u => u.Id == userAId);
            var customerAccountB = await checkDb
                .CustomerAccounts.IgnoreQueryFilters()
                .SingleAsync(u => u.Id == userBId);
            var customerAccountC = await checkDb
                .CustomerAccounts.IgnoreQueryFilters()
                .SingleAsync(u => u.Id == userSuspendedId);
            customerAccountA.PasswordHash.Should().Be("hash-tenant-a");
            customerAccountB.PasswordHash.Should().Be("updated-hash-tenant-b");
            customerAccountC.PasswordHash.Should().Be("hash-tenant-c");
        }
    }
}
