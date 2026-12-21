using System.Text.RegularExpressions;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Services;
using Identity.Infrastructure.Settings;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// End-to-end SQLite persistence tests verifying <see cref="SendPhoneVerificationCommandHandler"/>
/// and <see cref="VerifyPhoneCommandHandler"/> share the normalized phone-number OTP lookup key
/// even when the user has a non-null email address (enforcing cooldown and verification match).
/// </summary>
public sealed class PhoneVerificationPersistenceTests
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

    [Fact]
    public async Task PhoneVerification_WithEmailBearingUser_UsesPhoneKeyForCooldownAndVerifyRoundtrip()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        const string phone = "+201012345678";

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(userId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.CanAccessTenant(tenantId).Returns(true);

        await using (var seedDb = CreateDb(conn, currentUser))
        {
            await seedDb.Database.EnsureCreatedAsync();
            seedDb.Tenants.Add(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Nile Club",
                    Code = "nile",
                    IsActive = true,
                }
            );
            seedDb.CustomerAccounts.Add(
                new CustomerAccount
                {
                    Id = userId,
                    TenantId = tenantId,
                    Username = "omar_athlete",
                    FirstName = "Omar",
                    Email = "omar@club.test",
                    PhoneNumber = phone,
                    PasswordHash = "$s2$placeholder",
                    IsActive = true,
                    IsPhoneVerified = false,
                }
            );
            await seedDb.SaveChangesAsync();
        }

        var smsMessages = new List<string>();
        var smsSender = Substitute.For<ISmsSender>();
        smsSender
            .SendSmsAsync(phone, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                smsMessages.Add(ci.ArgAt<string>(1));
                return Task.CompletedTask;
            });

        var policySvc = Substitute.For<ISecurityPolicyService>();
        policySvc
            .GetEffectivePolicyAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new EffectiveSecurityPolicyDto(
                    tenantId,
                    new PasswordPolicyDto(8, 128, true, false, true, false, null, 5, true),
                    new LockoutPolicyDto(5, 15),
                    new MfaPolicyDto(false),
                    new SessionPolicyDto(30, 7, 60, null),
                    new VerificationPolicyDto(11, 15, MaxResendAttempts: 2, 30, 5, 60)
                )
            );

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        var verificationOpts = Microsoft.Extensions.Options.Options.Create(
            new VerificationSettings
            {
                VerifierKey = "test-otp-verifier-key-with-at-least-32-characters",
                ExpirationMinutes = 11,
                MaxResendAttempts = 2,
                ResendCooldownMinutes = 30,
                ResendWindowMinutes = 60,
                MaxVerificationAttempts = 5,
            }
        );

        await using (var sendDb = CreateDb(conn, currentUser))
        {
            var otpService = new OtpService(
                new OtpCodeRepository(sendDb),
                new IdentityUnitOfWork(sendDb),
                verificationOpts
            );
            var sendHandler = new SendPhoneVerificationCommandHandler(
                otpService,
                smsSender,
                new CustomerAccountRepository(sendDb),
                localizer,
                policySvc
            );

            // 1st + 2nd sends succeed (with leading/trailing whitespace normalized); 3rd hits MaxResendAttempts=2 cooldown
            await sendHandler.Handle(
                new SendPhoneVerificationCommand($"  {phone}  "),
                CancellationToken.None
            );
            await sendHandler.Handle(
                new SendPhoneVerificationCommand(phone),
                CancellationToken.None
            );
            await sendHandler.Handle(
                new SendPhoneVerificationCommand(phone),
                CancellationToken.None
            );
        }

        smsMessages.Count.Should().Be(2);
        smsMessages[0].Should().Contain("11 minutes");
        var staleCode = Regex.Match(smsMessages[0], @"\b(\d{6})\b").Groups[1].Value;
        var activeCode = Regex.Match(smsMessages[1], @"\b(\d{6})\b").Groups[1].Value;

        await using (var verifyDb = CreateDb(conn, currentUser))
        {
            var otpRows = await verifyDb.OtpCodes.AsNoTracking().ToListAsync();
            otpRows.Count.Should().Be(2);
            otpRows
                .Should()
                .OnlyContain(o =>
                    o.Email == phone && o.Purpose == (int)OtpPurpose.PhoneVerification
                );

            var otpService = new OtpService(
                new OtpCodeRepository(verifyDb),
                new IdentityUnitOfWork(verifyDb),
                verificationOpts
            );
            var verifyHandler = new VerifyPhoneCommandHandler(
                otpService,
                new CustomerAccountRepository(verifyDb),
                new IdentityUnitOfWork(verifyDb),
                localizer
            );

            var staleRes = await verifyHandler.Handle(
                new VerifyPhoneCommand(phone, staleCode),
                CancellationToken.None
            );
            staleRes.IsFailure.Should().BeTrue();
            staleRes.Error.Code.Should().Be(ErrorCodes.OtpInvalidOrExpired);

            var okRes = await verifyHandler.Handle(
                new VerifyPhoneCommand($" {phone} ", activeCode),
                CancellationToken.None
            );
            okRes.IsSuccess.Should().BeTrue();

            var replayRes = await verifyHandler.Handle(
                new VerifyPhoneCommand(phone, activeCode),
                CancellationToken.None
            );
            replayRes.IsFailure.Should().BeTrue();
            replayRes.Error.Code.Should().Be(ErrorCodes.OtpInvalidOrExpired);
        }

        await using (var checkDb = CreateDb(conn, currentUser))
        {
            var persisted = await checkDb
                .CustomerAccounts.IgnoreQueryFilters()
                .AsNoTracking()
                .SingleAsync(u => u.Id == userId);
            persisted.IsPhoneVerified.Should().BeTrue();
        }
    }
}
