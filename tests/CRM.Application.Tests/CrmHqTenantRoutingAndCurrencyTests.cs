using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Emails;
using Core.Application.Helpers;
using Core.Application.Localization;
using Core.Domain.Enums;
using Core.Domain.ReferenceData;
using Core.Infrastructure.Database;
using CRM.Application.Abstractions;
using CRM.Application.Commands.Leads;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.Persistence;
using CRM.Infrastructure.Persistence.Repositories;
using CRM.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace CRM.Application.Tests;

/// <summary>
/// Unit and persistence tests verifying CRM HQ default routing via <see cref="ITenantInfoResolver"/>,
/// country-aware idempotent <c>EGP</c> CRM settings seeding, internal <c>SCRIPE</c> brand/name collision protection,
/// and CR/LF email header sanitization in contact-sales lead handling.
/// </summary>
public sealed class CrmHqTenantRoutingAndCurrencyTests
{
    private static (
        SubmitContactSalesLeadCommandHandler Handler,
        ICrmLeadRepository LeadRepo,
        ICrmSalesActivityRepository ActivityRepo,
        IEmailSender EmailSender,
        ITenantInfoResolver TenantResolver,
        IConfiguration Configuration,
        Guid ResolvedScripeId
    ) CreateSut(string? configuredHqTenantId = null, bool wireScripeResolver = true)
    {
        var resolvedScripeId = Guid.NewGuid();
        var leadRepo = Substitute.For<ICrmLeadRepository>();
        leadRepo
            .FindActiveLeadByCompanyOrEmailAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((CrmLead?)null);
        leadRepo.CountTodayAsync(Arg.Any<CancellationToken>()).Returns(0);

        var activityRepo = Substitute.For<ICrmSalesActivityRepository>();
        var unitOfWork = Substitute.For<ICRMUnitOfWork>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc_{ci.Arg<Guid>()}");

        var emailSender = Substitute.For<IEmailSender>();
        emailSender.ForRole(Arg.Any<EmailSenderRole>()).Returns(emailSender);

        var urlResolver = Substitute.For<ITenantUrlResolver>();
        urlResolver
            .GetPlatformUrl(Arg.Any<string>())
            .Returns(ci => $"https://admin.scripe.org/{ci.Arg<string>()}");

        var configuration = Substitute.For<IConfiguration>();
        configuration["CRM:HqTenantId"].Returns(configuredHqTenantId);
        configuration["Leads:SalesNotificationEmail"].Returns("sales@scripe.org");

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        var scripeInfo = new TenantBasicInfo(
            resolvedScripeId,
            InternalTenantConstants.ScripeTenantName,
            InternalTenantConstants.ScripeTenantCode,
            IsInternal: true,
            CountryCode: InternalTenantConstants.ScripeCountryCode
        );

        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .SearchAsync(Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns([]);
        tenantResolver
            .GetInternalTenantIdsAsync(Arg.Any<CancellationToken>())
            .Returns(
                wireScripeResolver ? new HashSet<Guid> { resolvedScripeId } : new HashSet<Guid>()
            );
        tenantResolver
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                wireScripeResolver
                    ? new Dictionary<Guid, TenantBasicInfo> { [resolvedScripeId] = scripeInfo }
                    : new Dictionary<Guid, TenantBasicInfo>()
            );
        tenantResolver
            .GetByCodeAsync(InternalTenantConstants.ScripeTenantCode, Arg.Any<CancellationToken>())
            .Returns(wireScripeResolver ? scripeInfo : null);

        var handler = new SubmitContactSalesLeadCommandHandler(
            leadRepo,
            activityRepo,
            unitOfWork,
            idEncryption,
            emailSender,
            urlResolver,
            configuration,
            localizer,
            tenantResolver,
            NullLogger<SubmitContactSalesLeadCommandHandler>.Instance
        );

        return (
            handler,
            leadRepo,
            activityRepo,
            emailSender,
            tenantResolver,
            configuration,
            resolvedScripeId
        );
    }

    /// <summary>
    /// Verifies that unset, empty, <see cref="Guid.Empty"/>, and malformed <c>CRM:HqTenantId</c>
    /// configuration values fall back cleanly to the internal SCRIPE tenant resolved via <see cref="ITenantInfoResolver"/>.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("not-a-valid-guid")]
    public async Task SubmitContactSalesLead_WhenHqTenantIdUnsetEmptyOrInvalid_DefaultsToResolvedScripeTenant(
        string? configuredHq
    )
    {
        var (handler, leadRepo, activityRepo, _, _, _, resolvedScripeId) = CreateSut(configuredHq);
        var command = new SubmitContactSalesLeadCommand(
            CompanyName: "Nile Athletics Club",
            ContactName: "Omar Farouk",
            Email: "omar@nileathletics.example",
            Phone: "+201001112233",
            EditionKey: "sports-enterprise",
            Message: "Interested in multi-branch scheduling."
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await leadRepo
            .Received(1)
            .AddAsync(
                Arg.Is<CrmLead>(l => l.TenantId == resolvedScripeId),
                Arg.Any<CancellationToken>()
            );
        await activityRepo
            .Received(1)
            .AddAsync(
                Arg.Is<CrmSalesActivity>(a => a.TenantId == resolvedScripeId),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Verifies that public lead submission fails cleanly with <c>hq_tenant_unavailable</c>
    /// when <c>CRM:HqTenantId</c> is unset and the internal tenant cannot be resolved.
    /// </summary>
    [Fact]
    public async Task SubmitContactSalesLead_WhenHqTenantIdUnsetAndScripeUnresolved_ReturnsFailure()
    {
        var (handler, leadRepo, activityRepo, _, _, _, _) = CreateSut(
            configuredHqTenantId: null,
            wireScripeResolver: false
        );
        var command = new SubmitContactSalesLeadCommand(
            CompanyName: "Nile Athletics Club",
            ContactName: "Omar Farouk",
            Email: "omar@nileathletics.example",
            Phone: null,
            EditionKey: "sports-enterprise",
            Message: null
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("hq_tenant_unavailable");
        await leadRepo.DidNotReceive().AddAsync(Arg.Any<CrmLead>(), Arg.Any<CancellationToken>());
        await activityRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<CrmSalesActivity>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Verifies that an explicit valid non-empty <c>CRM:HqTenantId</c> configuration override is honored.
    /// </summary>
    [Fact]
    public async Task SubmitContactSalesLead_WhenHqTenantIdExplicitlyConfigured_RoutesToConfiguredTenant()
    {
        var explicitHqId = Guid.NewGuid();
        var (handler, leadRepo, activityRepo, _, _, _, _) = CreateSut(explicitHqId.ToString());
        var command = new SubmitContactSalesLeadCommand(
            CompanyName: "Alexandria Padel Club",
            ContactName: "Youssef Mansour",
            Email: "youssef@alexpadel.example",
            Phone: null,
            EditionKey: null,
            Message: null
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await leadRepo
            .Received(1)
            .AddAsync(
                Arg.Is<CrmLead>(l => l.TenantId == explicitHqId),
                Arg.Any<CancellationToken>()
            );
        await activityRepo
            .Received(1)
            .AddAsync(
                Arg.Is<CrmSalesActivity>(a => a.TenantId == explicitHqId),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Verifies that public contact-sales rejects internal <c>SCRIPE</c> brand/name spoofing attempts
    /// even when <see cref="ITenantInfoResolver.SearchAsync"/> filters out internal tenants.
    /// </summary>
    [Theory]
    [InlineData("SCRIPE")]
    [InlineData("scripe")]
    [InlineData("  scripe  ")]
    [InlineData("ＳＣＲＩＰＥ")]
    [InlineData("S\u200BCRIPE")]
    [InlineData("scripeapp")]
    [InlineData("scripe-app")]
    [InlineData("scripe.admin.scripe.org")]
    public async Task SubmitContactSalesLead_ReservedScripeBrandVariants_ReturnConflict_WhenSearchExcludesInternal(
        string spoofedCompany
    )
    {
        var (handler, leadRepo, _, emailSender, _, _, _) = CreateSut();
        var command = new SubmitContactSalesLeadCommand(
            CompanyName: spoofedCompany,
            ContactName: "External Prospect",
            Email: "prospect@example.com",
            Phone: null,
            EditionKey: "sports-enterprise",
            Message: "Testing brand collision"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be("workspace_exists");
        await leadRepo.DidNotReceive().AddAsync(Arg.Any<CrmLead>(), Arg.Any<CancellationToken>());
        await emailSender
            .DidNotReceive()
            .SendEmailAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Verifies that public contact-sales detects internal tenant <c>Name</c> and <c>CompanyName</c>
    /// collisions via <see cref="ITenantInfoResolver.GetInternalTenantIdsAsync"/> when <see cref="ITenantInfoResolver.SearchAsync"/> omits internal tenants.
    /// </summary>
    [Theory]
    [InlineData("SCRIPE HQ")]
    [InlineData("scripe hq")]
    [InlineData("SCRIPE Sports OS")]
    [InlineData("ＳＣＲＩＰＥ\u200B HQ")]
    public async Task SubmitContactSalesLead_MatchesInternalTenantNameOrCompanyName_EvenWhenSearchExcludesInternal(
        string candidateCompany
    )
    {
        var (handler, leadRepo, _, emailSender, tenantResolver, _, internalId) = CreateSut();
        tenantResolver
            .GetInternalTenantIdsAsync(Arg.Any<CancellationToken>())
            .Returns(new HashSet<Guid> { internalId });
        tenantResolver
            .GetByIdsAsync(
                Arg.Is<IEnumerable<Guid>>(ids => ids.Contains(internalId)),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, TenantBasicInfo>
                {
                    [internalId] = new TenantBasicInfo(
                        internalId,
                        Name: "SCRIPE HQ",
                        Code: InternalTenantConstants.ScripeTenantCode,
                        CompanyName: "SCRIPE Sports OS",
                        IsInternal: true,
                        CountryCode: InternalTenantConstants.ScripeCountryCode
                    ),
                }
            );

        var command = new SubmitContactSalesLeadCommand(
            CompanyName: candidateCompany,
            ContactName: "External Caller",
            Email: "caller@example.com",
            Phone: null,
            EditionKey: null,
            Message: null
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be("workspace_exists");
        await leadRepo.DidNotReceive().AddAsync(Arg.Any<CrmLead>(), Arg.Any<CancellationToken>());
        await emailSender
            .DidNotReceive()
            .SendEmailAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Verifies that CR/LF sequences in <c>CompanyName</c> and <c>ContactName</c> are stripped before
    /// formatting email subjects, lead titles, and sales activity summaries.
    /// </summary>
    [Fact]
    public async Task SubmitContactSalesLead_CrLfInCompanyOrContactName_SanitizesEmailSubjectsAndHeaders()
    {
        var (handler, leadRepo, activityRepo, emailSender, _, _, _) = CreateSut();
        var capturedSubjects = new List<string>();
        var capturedRecipients = new List<string>();
        emailSender
            .When(s =>
                s.SendEmailAsync(
                    Arg.Any<string>(),
                    Arg.Any<string>(),
                    Arg.Any<string>(),
                    Arg.Any<CancellationToken>()
                )
            )
            .Do(ci =>
            {
                capturedRecipients.Add(ci.ArgAt<string>(0));
                capturedSubjects.Add(ci.ArgAt<string>(1));
            });

        var command = new SubmitContactSalesLeadCommand(
            CompanyName: "Acme\r\nBcc: attacker@evil.example",
            ContactName: "Jane\nSubject: Hijacked\rDoe",
            Email: "jane@acme.example",
            Phone: null,
            EditionKey: "sports-enterprise",
            Message: "Multi-line\nmessage body is fine in body"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        capturedSubjects.Should().HaveCount(2);
        capturedSubjects.Should().OnlyContain(s => !s.Contains('\r') && !s.Contains('\n'));
        capturedSubjects[0]
            .Should()
            .StartWith("We received your request - Acme Bcc: attacker@evil.example");
        capturedSubjects[1]
            .Should()
            .Be("New CRM Lead: Acme Bcc: attacker@evil.example (Jane Subject: Hijacked Doe)");
        capturedRecipients.Should().OnlyContain(r => !r.Contains('\r') && !r.Contains('\n'));

        await leadRepo
            .Received(1)
            .AddAsync(
                Arg.Is<CrmLead>(l =>
                    l.Title != null && !l.Title.Contains('\r') && !l.Title.Contains('\n')
                ),
                Arg.Any<CancellationToken>()
            );
        await activityRepo
            .Received(1)
            .AddAsync(
                Arg.Is<CrmSalesActivity>(a =>
                    !a.Summary.Contains('\r') && !a.Summary.Contains('\n')
                ),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>
    /// Verifies that <see cref="CrmSettingsSeeder.SeedDefaultTenantSettingsBatchAsync"/> uses
    /// <see cref="CountryCurrencyMap"/> currency mappings to seed <c>EGP</c> for <c>SCRIPE</c>,
    /// upgrades stale <c>SAR</c> defaults on <c>SCRIPE</c>, and preserves operator customizations.
    /// </summary>
    [Fact]
    public async Task SeedDefaultTenantSettingsBatchAsync_SeedsEgpForScripeTenant_AndPreservesCustomizations()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var options = new DbContextOptionsBuilder<SqlServerCRMDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var scripeId = Guid.NewGuid();
        var internalIds = new HashSet<Guid> { scripeId };
        var currencies = new Dictionary<Guid, string>
        {
            [scripeId] = CountryCurrencyMap
                .Resolve(InternalTenantConstants.ScripeCountryCode)
                .ToString(),
        };

        await using (var crmDb = new SqlServerCRMDbContext(options, new DatabaseOptions()))
        {
            await CrmSettingsSeeder.SeedDefaultTenantSettingsBatchAsync(
                crmDb,
                null,
                [scripeId],
                currencies,
                internalIds
            );

            var row = await crmDb
                .TenantSettings.IgnoreQueryFilters()
                .FirstAsync(s => s.TenantId == scripeId);
            row.BaseCurrencyCode.Should().Be("EGP");
            row.DefaultDealCurrencyCode.Should().Be("EGP");

            // Simulate an earlier legacy seed ("SAR") on SCRIPE and confirm idempotent upgrade to EGP.
            row.BaseCurrencyCode = "SAR";
            row.DefaultDealCurrencyCode = "SAR";
            await crmDb.SaveChangesAsync();
        }

        await using (var upgradeDb = new SqlServerCRMDbContext(options, new DatabaseOptions()))
        {
            await CrmSettingsSeeder.SeedDefaultTenantSettingsBatchAsync(
                upgradeDb,
                null,
                [scripeId],
                currencies,
                internalIds
            );

            var upgraded = await upgradeDb
                .TenantSettings.IgnoreQueryFilters()
                .FirstAsync(s => s.TenantId == scripeId);
            upgraded.BaseCurrencyCode.Should().Be("EGP");
            upgraded.DefaultDealCurrencyCode.Should().Be("EGP");

            // Operator customizes SCRIPE to USD -> subsequent re-seed must NOT overwrite it.
            upgraded.BaseCurrencyCode = "USD";
            upgraded.DefaultDealCurrencyCode = "USD";
            await upgradeDb.SaveChangesAsync();
        }

        await using (var verifyDb = new SqlServerCRMDbContext(options, new DatabaseOptions()))
        {
            await CrmSettingsSeeder.SeedDefaultTenantSettingsBatchAsync(
                verifyDb,
                null,
                [scripeId],
                currencies,
                internalIds
            );

            var preserved = await verifyDb
                .TenantSettings.IgnoreQueryFilters()
                .FirstAsync(s => s.TenantId == scripeId);
            preserved.BaseCurrencyCode.Should().Be("USD");
            preserved.DefaultDealCurrencyCode.Should().Be("USD");
        }
    }

    /// <summary>
    /// Verifies that <see cref="CRMModuleSeeder"/> resolves tenant country codes via
    /// <see cref="CountryCurrencyMap"/> (<c>EG</c> to <c>EGP</c>, <c>AE</c> to <c>AED</c>)
    /// while preserving customized commercial customer CRM settings on subsequent runs.
    /// </summary>
    [Fact]
    public async Task CRMModuleSeeder_ResolvesCountryCurrencyMap_AndPreservesCustomizedCustomerSettings()
    {
        var scripeId = Guid.NewGuid();
        var uaeCustomerId = Guid.NewGuid();
        var customCustomerId = Guid.NewGuid();

        var resolver = Substitute.For<ITenantInfoResolver>();
        resolver
            .GetPagedAsync(1, Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(
                (
                    (IReadOnlyList<TenantBasicInfo>)
                        [
                            new TenantBasicInfo(
                                scripeId,
                                "SCRIPE",
                                "SCRIPE",
                                IsInternal: true,
                                CountryCode: "EG"
                            ),
                            new TenantBasicInfo(
                                uaeCustomerId,
                                "Desert Falcons",
                                "FALCON",
                                IsInternal: false,
                                CountryCode: "AE"
                            ),
                            new TenantBasicInfo(
                                customCustomerId,
                                "Customized Club",
                                "CUSTOM",
                                IsInternal: false,
                                CountryCode: "EG"
                            ),
                        ],
                    3
                )
            );

        var dbName = Guid.NewGuid().ToString("N");
        var options = new DbContextOptionsBuilder<SqlServerCRMDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        await using (var preSeedCtx = new SqlServerCRMDbContext(options, new DatabaseOptions()))
        {
            await preSeedCtx.TenantSettings.AddAsync(
                new CrmTenantSettings
                {
                    Id = Guid.NewGuid(),
                    TenantId = customCustomerId,
                    BaseCurrencyCode = "SAR",
                    DefaultDealCurrencyCode = "EUR",
                    CustomFieldsConfigJson = "{}",
                }
            );
            await preSeedCtx.SaveChangesAsync();
        }

        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(resolver);
        services.AddScoped<CRMDbContext>(_ => new SqlServerCRMDbContext(
            options,
            new DatabaseOptions()
        ));

        await using var sp = services.BuildServiceProvider();
        var seeder = new CRMModuleSeeder();

        await seeder.SeedAsync(sp);
        await seeder.SeedAsync(sp);

        await using var verifyCtx = new SqlServerCRMDbContext(options, new DatabaseOptions());
        var scripeSettings = await verifyCtx
            .TenantSettings.IgnoreQueryFilters()
            .FirstAsync(s => s.TenantId == scripeId);
        scripeSettings.BaseCurrencyCode.Should().Be("EGP");
        scripeSettings.DefaultDealCurrencyCode.Should().Be("EGP");

        var uaeSettings = await verifyCtx
            .TenantSettings.IgnoreQueryFilters()
            .FirstAsync(s => s.TenantId == uaeCustomerId);
        uaeSettings.BaseCurrencyCode.Should().Be("AED");
        uaeSettings.DefaultDealCurrencyCode.Should().Be("AED");

        // Commercial customer settings already persisted must never be overwritten.
        var customSettings = await verifyCtx
            .TenantSettings.IgnoreQueryFilters()
            .FirstAsync(s => s.TenantId == customCustomerId);
        customSettings.BaseCurrencyCode.Should().Be("SAR");
        customSettings.DefaultDealCurrencyCode.Should().Be("EUR");
    }

    /// <summary>
    /// Verifies that <see cref="CrmSettingsRepository.GetOrCreateTenantSettingsAsync"/> defaults
    /// unseeded internal tenant settings to the tenant country currency (<c>EGP</c>) when
    /// resolved via <see cref="ITenantInfoResolver"/>.
    /// </summary>
    [Fact]
    public async Task CrmSettingsRepository_GetOrCreateTenantSettingsAsync_DefaultsScripeToEgp()
    {
        var options = new DbContextOptionsBuilder<SqlServerCRMDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        var scripeId = Guid.NewGuid();
        var tenantResolver = Substitute.For<ITenantInfoResolver>();
        tenantResolver
            .GetByIdAsync(scripeId, Arg.Any<CancellationToken>())
            .Returns(
                new TenantBasicInfo(
                    scripeId,
                    InternalTenantConstants.ScripeTenantName,
                    InternalTenantConstants.ScripeTenantCode,
                    IsInternal: true,
                    CountryCode: InternalTenantConstants.ScripeCountryCode
                )
            );

        await using var crmDb = new SqlServerCRMDbContext(options, new DatabaseOptions());
        var repo = new CrmSettingsRepository(crmDb, tenantResolver);

        var scripeDefault = await repo.GetOrCreateTenantSettingsAsync(scripeId);
        scripeDefault.BaseCurrencyCode.Should().Be("EGP");
        scripeDefault.DefaultDealCurrencyCode.Should().Be("EGP");

        var customerDefault = await repo.GetOrCreateTenantSettingsAsync(Guid.NewGuid());
        customerDefault.BaseCurrencyCode.Should().Be("SAR");
        customerDefault.DefaultDealCurrencyCode.Should().Be("SAR");
    }
}
