using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using Core.Infrastructure.Database;
using CRM.Application.Abstractions;
using CRM.Application.Queries.Accounts;
using CRM.Application.Queries.Activities;
using CRM.Application.Queries.Contacts;
using CRM.Application.Queries.Leads;
using CRM.Application.Queries.Opportunities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using CRM.Infrastructure.Persistence.Repositories;
using CRM.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using TestCommon.Authorization;

namespace CRM.Application.Tests.Queries;

/// <summary>
/// Server-side sorting tests covering allowlisted columns, case-insensitive direction,
/// tie-breaking, FLS side-channel fallback, and invalid sortBy fallback across all CRM list queries.
/// </summary>
public sealed class CrmListSortingTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _callerUserId = Guid.NewGuid();

    private FakeCurrentUser CreateCaller(params string[] permissions) =>
        FakeCurrentUser
            .Authenticated()
            .ForTenant(_tenantId)
            .WithId(_callerUserId)
            .WithPermissions(permissions);

    private static PostgreSqlCRMDbContext CreateInMemoryContext(ICurrentUser caller)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlCRMDbContext>()
            .UseInMemoryDatabase("crm-sorting-" + Guid.NewGuid().ToString("N"))
            .Options;
        return new PostgreSqlCRMDbContext(options, new DatabaseOptions(), caller);
    }

    private static IIdEncryptionService CreateStrictEncryptor()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => "enc_" + ci.Arg<Guid>().ToString("N"));
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var raw = ci.Arg<string>();
                if (
                    raw is not null
                    && raw.StartsWith("enc_", StringComparison.Ordinal)
                    && Guid.TryParseExact(raw.AsSpan(4), "N", out var parsed)
                )
                {
                    return (Guid?)parsed;
                }

                return null;
            });
        return enc;
    }

    private static IRestrictedFieldsResolver CreateFlsResolver(params string[] restrictedFields)
    {
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(restrictedFields, StringComparer.OrdinalIgnoreCase));
        return fls;
    }

    [Fact]
    public async Task GetLeadsQuery_SupportsAllowlistedSortAscDesc_TieBreaksById_AndFallsBackOnUnknownOrFls()
    {
        var caller = CreateCaller("crm.leads.read");
        await using var db = CreateInMemoryContext(caller);
        var enc = CreateStrictEncryptor();
        var baseTime = new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc);

        var idLow = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var idHigh = Guid.Parse("00000000-0000-0000-0000-000000000002");
        var idMid = Guid.Parse("00000000-0000-0000-0000-000000000003");

        var lead1 = new CrmLead
        {
            Id = idHigh,
            TenantId = _tenantId,
            OwnerUserId = _callerUserId,
            Title = "Beta Inquiry",
            FirstName = "Omar",
            LastName = "Zaid",
            CompanyName = "Beta Co",
            Status = LeadStatus.Working,
            EstimatedValue = 50_000m,
            Source = "Website",
        };
        var lead2 = new CrmLead
        {
            Id = idLow,
            TenantId = _tenantId,
            OwnerUserId = _callerUserId,
            Title = "Alpha Inquiry",
            FirstName = "Ali",
            LastName = "Hassan",
            CompanyName = "Zeta Co",
            Status = LeadStatus.Qualified,
            EstimatedValue = 10_000m,
            Source = "Referral",
        };
        var lead3 = new CrmLead
        {
            Id = idMid,
            TenantId = _tenantId,
            OwnerUserId = _callerUserId,
            Title = "Gamma Inquiry",
            FirstName = "Zainab",
            LastName = "Noor",
            CompanyName = "Alpha Co",
            Status = LeadStatus.New,
            EstimatedValue = 90_000m,
            Source = "Event",
        };
        db.Leads.AddRange(lead1, lead2, lead3);
        await db.SaveChangesAsync();

        lead1.CreatedAt = baseTime.AddDays(2);
        lead2.CreatedAt = baseTime.AddDays(2);
        lead3.CreatedAt = baseTime;
        await db.SaveChangesAsync();

        var handler = new GetLeadsQueryHandler(
            new CrmLeadRepository(db),
            new CrmRecordVisibilityPolicy(db),
            caller,
            enc,
            CreateFlsResolver()
        );

        var defaultRes = await handler.Handle(new GetLeadsQuery(), CancellationToken.None);
        defaultRes.IsSuccess.Should().BeTrue();
        defaultRes
            .Value.Items.Select(x => x.Title)
            .Should()
            .Equal("Alpha Inquiry", "Beta Inquiry", "Gamma Inquiry");

        var titleAsc = await handler.Handle(
            new GetLeadsQuery(SortBy: "TITLE", SortDirection: "ASC"),
            CancellationToken.None
        );
        titleAsc
            .Value.Items.Select(x => x.Title)
            .Should()
            .Equal("Alpha Inquiry", "Beta Inquiry", "Gamma Inquiry");

        var titleDesc = await handler.Handle(
            new GetLeadsQuery(SortBy: "title", SortDirection: "desc"),
            CancellationToken.None
        );
        titleDesc
            .Value.Items.Select(x => x.Title)
            .Should()
            .Equal("Gamma Inquiry", "Beta Inquiry", "Alpha Inquiry");

        var fullNameAsc = await handler.Handle(
            new GetLeadsQuery(SortBy: "fullName", SortDirection: "asc"),
            CancellationToken.None
        );
        fullNameAsc
            .Value.Items.Select(x => x.FullName)
            .Should()
            .Equal("Ali Hassan", "Omar Zaid", "Zainab Noor");

        var companyAsc = await handler.Handle(
            new GetLeadsQuery(SortBy: "companyName", SortDirection: "asc"),
            CancellationToken.None
        );
        companyAsc
            .Value.Items.Select(x => x.CompanyName)
            .Should()
            .Equal("Alpha Co", "Beta Co", "Zeta Co");

        var statusDesc = await handler.Handle(
            new GetLeadsQuery(SortBy: "status", SortDirection: "desc"),
            CancellationToken.None
        );
        statusDesc
            .Value.Items.Select(x => x.Status)
            .Should()
            .Equal(LeadStatus.Qualified, LeadStatus.Working, LeadStatus.New);

        var valueDesc = await handler.Handle(
            new GetLeadsQuery(SortBy: "estimatedValue", SortDirection: "desc"),
            CancellationToken.None
        );
        valueDesc
            .Value.Items.Select(x => x.EstimatedValue)
            .Should()
            .Equal(90_000m, 50_000m, 10_000m);

        var sourceAsc = await handler.Handle(
            new GetLeadsQuery(SortBy: "source", SortDirection: "asc"),
            CancellationToken.None
        );
        sourceAsc.Value.Items.Select(x => x.Source).Should().Equal("Event", "Referral", "Website");

        var createdAsc = await handler.Handle(
            new GetLeadsQuery(SortBy: "createdAt", SortDirection: "asc"),
            CancellationToken.None
        );
        createdAsc
            .Value.Items.Select(x => x.Title)
            .Should()
            .Equal("Gamma Inquiry", "Alpha Inquiry", "Beta Inquiry");

        var unknownFallback = await handler.Handle(
            new GetLeadsQuery(SortBy: "title; DROP TABLE crm_leads--", SortDirection: "asc"),
            CancellationToken.None
        );
        unknownFallback.IsSuccess.Should().BeTrue();
        unknownFallback
            .Value.Items.Select(x => x.Title)
            .Should()
            .Equal("Alpha Inquiry", "Beta Inquiry", "Gamma Inquiry");

        var flsBlockedHandler = new GetLeadsQueryHandler(
            new CrmLeadRepository(db),
            new CrmRecordVisibilityPolicy(db),
            caller,
            enc,
            CreateFlsResolver("estimatedValue")
        );
        var flsFallback = await flsBlockedHandler.Handle(
            new GetLeadsQuery(SortBy: "estimatedValue", SortDirection: "asc"),
            CancellationToken.None
        );
        flsFallback.IsSuccess.Should().BeTrue();
        flsFallback
            .Value.Items.Select(x => x.Title)
            .Should()
            .Equal("Alpha Inquiry", "Beta Inquiry", "Gamma Inquiry");
    }

    [Fact]
    public async Task GetOpportunitiesQuery_SupportsAllowlistedSortIncludingProbability_AndFallsBackSafely()
    {
        var caller = CreateCaller("crm.opportunities.read");
        await using var db = CreateInMemoryContext(caller);
        var enc = CreateStrictEncryptor();
        var baseTime = new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc);

        var pipelineId = Guid.NewGuid();
        var stageDiscovery = new CrmPipelineStage
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PipelineId = pipelineId,
            StageKey = "default.discovery",
            LabelEn = "Discovery",
            SortOrder = 1,
            ProbabilityPercent = 10,
        };
        var stageProposal = new CrmPipelineStage
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PipelineId = pipelineId,
            StageKey = "default.proposal",
            LabelEn = "Proposal",
            SortOrder = 2,
            ProbabilityPercent = 75,
        };
        var stageNegotiation = new CrmPipelineStage
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            PipelineId = pipelineId,
            StageKey = "default.negotiation",
            LabelEn = "Negotiation",
            SortOrder = 3,
            ProbabilityPercent = 90,
        };
        db.PipelineStages.AddRange(stageDiscovery, stageProposal, stageNegotiation);

        var opp1 = new CrmOpportunity
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000011"),
            TenantId = _tenantId,
            OwnerUserId = _callerUserId,
            PipelineId = pipelineId,
            StageId = stageProposal.Id,
            StageKey = "default.proposal",
            StageLabelEnSnapshot = "Proposal",
            Title = "Cedar Deal",
            Status = OpportunityStatus.Open,
            EstimatedAmount = 200_000m,
            TargetCloseDate = baseTime.AddDays(30),
        };
        var opp2 = new CrmOpportunity
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000012"),
            TenantId = _tenantId,
            OwnerUserId = _callerUserId,
            PipelineId = pipelineId,
            StageId = stageDiscovery.Id,
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            Title = "Apex Deal",
            Status = OpportunityStatus.Won,
            EstimatedAmount = 500_000m,
            TargetCloseDate = baseTime.AddDays(10),
        };
        var opp3 = new CrmOpportunity
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000013"),
            TenantId = _tenantId,
            OwnerUserId = _callerUserId,
            PipelineId = pipelineId,
            StageId = stageNegotiation.Id,
            StageKey = "default.negotiation",
            StageLabelEnSnapshot = "Negotiation",
            Title = "Beacon Deal",
            Status = OpportunityStatus.Lost,
            EstimatedAmount = 100_000m,
            TargetCloseDate = baseTime.AddDays(20),
        };
        db.Opportunities.AddRange(opp1, opp2, opp3);
        await db.SaveChangesAsync();

        opp1.CreatedAt = baseTime.AddDays(1);
        opp2.CreatedAt = baseTime.AddDays(3);
        opp3.CreatedAt = baseTime.AddDays(2);
        await db.SaveChangesAsync();

        var handler = new GetOpportunitiesQueryHandler(
            new CrmOpportunityRepository(db),
            new CrmRecordVisibilityPolicy(db),
            caller,
            enc,
            CreateFlsResolver()
        );

        var defaultRes = await handler.Handle(new GetOpportunitiesQuery(), CancellationToken.None);
        defaultRes
            .Value.Items.Select(x => x.Title)
            .Should()
            .Equal("Apex Deal", "Beacon Deal", "Cedar Deal");

        var titleAsc = await handler.Handle(
            new GetOpportunitiesQuery(SortBy: "title", SortDirection: "asc"),
            CancellationToken.None
        );
        titleAsc
            .Value.Items.Select(x => x.Title)
            .Should()
            .Equal("Apex Deal", "Beacon Deal", "Cedar Deal");

        var stageDesc = await handler.Handle(
            new GetOpportunitiesQuery(SortBy: "stageKey", SortDirection: "desc"),
            CancellationToken.None
        );
        stageDesc
            .Value.Items.Select(x => x.StageKey)
            .Should()
            .Equal("default.proposal", "default.negotiation", "default.discovery");

        var statusAsc = await handler.Handle(
            new GetOpportunitiesQuery(SortBy: "status", SortDirection: "asc"),
            CancellationToken.None
        );
        statusAsc
            .Value.Items.Select(x => x.Status)
            .Should()
            .Equal(OpportunityStatus.Open, OpportunityStatus.Won, OpportunityStatus.Lost);

        var amountDesc = await handler.Handle(
            new GetOpportunitiesQuery(SortBy: "estimatedAmount", SortDirection: "desc"),
            CancellationToken.None
        );
        amountDesc
            .Value.Items.Select(x => x.EstimatedAmount)
            .Should()
            .Equal(500_000m, 200_000m, 100_000m);

        var probAsc = await handler.Handle(
            new GetOpportunitiesQuery(SortBy: "probability", SortDirection: "ASC"),
            CancellationToken.None
        );
        probAsc
            .Value.Items.Select(x => x.Title)
            .Should()
            .Equal("Apex Deal", "Cedar Deal", "Beacon Deal");

        var probDesc = await handler.Handle(
            new GetOpportunitiesQuery(SortBy: "probability", SortDirection: "desc"),
            CancellationToken.None
        );
        probDesc
            .Value.Items.Select(x => x.Title)
            .Should()
            .Equal("Beacon Deal", "Cedar Deal", "Apex Deal");

        var closeDateAsc = await handler.Handle(
            new GetOpportunitiesQuery(SortBy: "targetCloseDate", SortDirection: "asc"),
            CancellationToken.None
        );
        closeDateAsc
            .Value.Items.Select(x => x.Title)
            .Should()
            .Equal("Apex Deal", "Beacon Deal", "Cedar Deal");

        var createdAsc = await handler.Handle(
            new GetOpportunitiesQuery(SortBy: "createdAt", SortDirection: "asc"),
            CancellationToken.None
        );
        createdAsc
            .Value.Items.Select(x => x.Title)
            .Should()
            .Equal("Cedar Deal", "Beacon Deal", "Apex Deal");

        var invalidFallback = await handler.Handle(
            new GetOpportunitiesQuery(SortBy: "unknownColumn", SortDirection: "asc"),
            CancellationToken.None
        );
        invalidFallback
            .Value.Items.Select(x => x.Title)
            .Should()
            .Equal("Apex Deal", "Beacon Deal", "Cedar Deal");

        var flsBlockedHandler = new GetOpportunitiesQueryHandler(
            new CrmOpportunityRepository(db),
            new CrmRecordVisibilityPolicy(db),
            caller,
            enc,
            CreateFlsResolver("estimatedAmount")
        );
        var flsFallback = await flsBlockedHandler.Handle(
            new GetOpportunitiesQuery(SortBy: "estimatedAmount", SortDirection: "asc"),
            CancellationToken.None
        );
        flsFallback
            .Value.Items.Select(x => x.Title)
            .Should()
            .Equal("Apex Deal", "Beacon Deal", "Cedar Deal");
    }

    [Fact]
    public async Task GetAccountsQuery_SupportsSqlColumnsCountsAndContactNameSorting()
    {
        var caller = CreateCaller("crm.accounts.read");
        await using var db = CreateInMemoryContext(caller);
        var enc = CreateStrictEncryptor();
        var baseTime = new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc);

        var contactZ = Guid.NewGuid();
        var contactA = Guid.NewGuid();
        var contactM = Guid.NewGuid();

        var acc1 = new CrmAccountContactRef
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000021"),
            TenantId = _tenantId,
            OwnerUserId = _callerUserId,
            CanonicalContactId = contactZ,
            CommercialTierCode = "Standard",
            PreferredCurrencyCode = "USD",
            CreatedAt = baseTime.AddDays(3),
        };
        var acc2 = new CrmAccountContactRef
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000022"),
            TenantId = _tenantId,
            OwnerUserId = _callerUserId,
            CanonicalContactId = contactA,
            CommercialTierCode = "Enterprise",
            PreferredCurrencyCode = "AED",
            CreatedAt = baseTime.AddDays(1),
        };
        var acc3 = new CrmAccountContactRef
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000023"),
            TenantId = _tenantId,
            OwnerUserId = _callerUserId,
            CanonicalContactId = contactM,
            CommercialTierCode = "MidMarket",
            PreferredCurrencyCode = "SAR",
            CreatedAt = baseTime.AddDays(2),
        };
        db.AccountContactRefs.AddRange(acc1, acc2, acc3);

        db.PersonContactRefs.AddRange(
            new CrmPersonContactRef
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OwnerUserId = _callerUserId,
                PersonContactId = Guid.NewGuid(),
                PrimaryAccountId = acc2.Id,
            },
            new CrmPersonContactRef
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OwnerUserId = _callerUserId,
                PersonContactId = Guid.NewGuid(),
                PrimaryAccountId = acc2.Id,
            },
            new CrmPersonContactRef
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OwnerUserId = _callerUserId,
                PersonContactId = Guid.NewGuid(),
                PrimaryAccountId = acc3.Id,
            }
        );

        db.Opportunities.Add(
            new CrmOpportunity
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OwnerUserId = _callerUserId,
                AccountId = acc1.Id,
                Title = "Opp 1",
                StageKey = "default.discovery",
                StageLabelEnSnapshot = "Discovery",
            }
        );
        await db.SaveChangesAsync();

        acc1.CreatedAt = baseTime.AddDays(3);
        acc2.CreatedAt = baseTime.AddDays(1);
        acc3.CreatedAt = baseTime.AddDays(2);
        await db.SaveChangesAsync();

        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        contactRead
            .GetContactSummariesAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, CrmContactMaskedSummaryDto>
                {
                    [contactZ] = new(contactZ, "Zeta Club", null, "Organization", true),
                    [contactA] = new(contactA, "Alpha Holdings", null, "Organization", true),
                    [contactM] = new(contactM, "Meridian Sports", null, "Organization", true),
                }
            );

        var handler = new GetAccountsQueryHandler(
            new CrmAccountContactRefRepository(db),
            new CrmPersonContactRefRepository(db),
            new CrmOpportunityRepository(db),
            new CrmRecordVisibilityPolicy(db),
            caller,
            enc,
            contactRead
        );

        var tierAsc = await handler.Handle(
            new GetAccountsQuery(SortBy: "commercialTierCode", SortDirection: "asc"),
            CancellationToken.None
        );
        tierAsc
            .Value.Items.Select(x => x.CommercialTierCode)
            .Should()
            .Equal("Enterprise", "MidMarket", "Standard");

        var contactsDesc = await handler.Handle(
            new GetAccountsQuery(SortBy: "linkedContactsCount", SortDirection: "desc"),
            CancellationToken.None
        );
        contactsDesc.Value.Items.Select(x => x.LinkedContactsCount).Should().Equal(2, 1, 0);

        var oppsDesc = await handler.Handle(
            new GetAccountsQuery(SortBy: "activeOpportunitiesCount", SortDirection: "desc"),
            CancellationToken.None
        );
        oppsDesc.Value.Items.Select(x => x.ActiveOpportunitiesCount).Should().Equal(1, 0, 0);

        var nameAsc = await handler.Handle(
            new GetAccountsQuery(SortBy: "contactLegalNameEn", SortDirection: "asc"),
            CancellationToken.None
        );
        nameAsc
            .Value.Items.Select(x => x.ContactLegalNameEn)
            .Should()
            .Equal("Alpha Holdings", "Meridian Sports", "Zeta Club");

        var nameDesc = await handler.Handle(
            new GetAccountsQuery(SortBy: "contactLegalNameEn", SortDirection: "desc"),
            CancellationToken.None
        );
        nameDesc
            .Value.Items.Select(x => x.ContactLegalNameEn)
            .Should()
            .Equal("Zeta Club", "Meridian Sports", "Alpha Holdings");

        var fallback = await handler.Handle(
            new GetAccountsQuery(SortBy: "invalidField", SortDirection: "asc"),
            CancellationToken.None
        );
        fallback
            .Value.Items.Select(x => x.ContactLegalNameEn)
            .Should()
            .Equal("Zeta Club", "Meridian Sports", "Alpha Holdings");
    }

    [Fact]
    public async Task GetContactsQuery_SupportsSqlColumnsAndContactNameSorting_WithFlsFallback()
    {
        var caller = CreateCaller("crm.contacts.read");
        await using var db = CreateInMemoryContext(caller);
        var enc = CreateStrictEncryptor();
        var baseTime = new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc);

        var p1 = Guid.NewGuid();
        var p2 = Guid.NewGuid();
        var p3 = Guid.NewGuid();

        var c1 = new CrmPersonContactRef
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000031"),
            TenantId = _tenantId,
            OwnerUserId = _callerUserId,
            PersonContactId = p1,
            JobTitleSnapshot = "VP Sales",
            DepartmentName = "Revenue",
        };
        var c2 = new CrmPersonContactRef
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000032"),
            TenantId = _tenantId,
            OwnerUserId = _callerUserId,
            PersonContactId = p2,
            JobTitleSnapshot = "Analyst",
            DepartmentName = "Finance",
        };
        var c3 = new CrmPersonContactRef
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000033"),
            TenantId = _tenantId,
            OwnerUserId = _callerUserId,
            PersonContactId = p3,
            JobTitleSnapshot = "Director",
            DepartmentName = "Operations",
        };
        db.PersonContactRefs.AddRange(c1, c2, c3);
        await db.SaveChangesAsync();

        c1.CreatedAt = baseTime.AddDays(3);
        c2.CreatedAt = baseTime.AddDays(1);
        c3.CreatedAt = baseTime.AddDays(2);
        await db.SaveChangesAsync();

        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        contactRead
            .GetContactSummariesAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, CrmContactMaskedSummaryDto>
                {
                    [p1] = new(p1, "Tariq Mansour", null, "Person", true),
                    [p2] = new(p2, "Amina Khalil", null, "Person", true),
                    [p3] = new(p3, "Karim Adel", null, "Person", true),
                }
            );

        var handler = new GetContactsQueryHandler(
            new CrmPersonContactRefRepository(db),
            new CrmAccountContactRefRepository(db),
            new CrmRecordVisibilityPolicy(db),
            caller,
            enc,
            contactRead,
            CreateFlsResolver()
        );

        var titleAsc = await handler.Handle(
            new GetContactsQuery(SortBy: "jobTitleSnapshot", SortDirection: "asc"),
            CancellationToken.None
        );
        titleAsc
            .Value.Items.Select(x => x.JobTitleSnapshot)
            .Should()
            .Equal("Analyst", "Director", "VP Sales");

        var nameAsc = await handler.Handle(
            new GetContactsQuery(SortBy: "personLegalNameEn", SortDirection: "asc"),
            CancellationToken.None
        );
        nameAsc
            .Value.Items.Select(x => x.PersonLegalNameEn)
            .Should()
            .Equal("Amina Khalil", "Karim Adel", "Tariq Mansour");

        var nameDesc = await handler.Handle(
            new GetContactsQuery(SortBy: "personLegalNameEn", SortDirection: "desc"),
            CancellationToken.None
        );
        nameDesc
            .Value.Items.Select(x => x.PersonLegalNameEn)
            .Should()
            .Equal("Tariq Mansour", "Karim Adel", "Amina Khalil");

        var flsHandler = new GetContactsQueryHandler(
            new CrmPersonContactRefRepository(db),
            new CrmAccountContactRefRepository(db),
            new CrmRecordVisibilityPolicy(db),
            caller,
            enc,
            contactRead,
            CreateFlsResolver("jobTitleSnapshot")
        );
        var flsFallback = await flsHandler.Handle(
            new GetContactsQuery(SortBy: "jobTitleSnapshot", SortDirection: "asc"),
            CancellationToken.None
        );
        flsFallback
            .Value.Items.Select(x => x.PersonLegalNameEn)
            .Should()
            .Equal("Tariq Mansour", "Karim Adel", "Amina Khalil");
    }

    [Fact]
    public async Task GetSalesActivitiesQuery_SupportsAllowlistedSortAcrossVisibleAndScopedPaths()
    {
        var caller = CreateCaller("crm.activities.read");
        await using var db = CreateInMemoryContext(caller);
        var enc = CreateStrictEncryptor();
        var baseTime = new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc);

        var accId = Guid.NewGuid();
        db.AccountContactRefs.Add(
            new CrmAccountContactRef
            {
                Id = accId,
                TenantId = _tenantId,
                OwnerUserId = _callerUserId,
                CanonicalContactId = Guid.NewGuid(),
            }
        );

        db.SalesActivities.AddRange(
            new CrmSalesActivity
            {
                Id = Guid.Parse("00000000-0000-0000-0000-000000000041"),
                TenantId = _tenantId,
                AccountId = accId,
                ActivityKind = SalesActivityKind.Note,
                Summary = "Call Followup",
                ActorUserId = _callerUserId,
                ActorDisplaySnapshot = "Zaid",
                OccurredAtUtc = baseTime.AddHours(3),
            },
            new CrmSalesActivity
            {
                Id = Guid.Parse("00000000-0000-0000-0000-000000000042"),
                TenantId = _tenantId,
                AccountId = accId,
                ActivityKind = SalesActivityKind.MeetingLog,
                Summary = "Alignment Sync",
                ActorUserId = _callerUserId,
                ActorDisplaySnapshot = "Amira",
                OccurredAtUtc = baseTime.AddHours(1),
            },
            new CrmSalesActivity
            {
                Id = Guid.Parse("00000000-0000-0000-0000-000000000043"),
                TenantId = _tenantId,
                AccountId = accId,
                ActivityKind = SalesActivityKind.CallLog,
                Summary = "Proposal Review",
                ActorUserId = _callerUserId,
                ActorDisplaySnapshot = "Hassan",
                OccurredAtUtc = baseTime.AddHours(2),
            }
        );
        await db.SaveChangesAsync();

        var followUpService = Substitute.For<ICrmFollowUpTaskService>();
        var handler = new GetSalesActivitiesQueryHandler(
            new CrmSalesActivityRepository(db),
            new CrmLeadRepository(db),
            new CrmAccountContactRefRepository(db),
            new CrmOpportunityRepository(db),
            new CrmRecordVisibilityPolicy(db),
            followUpService,
            caller,
            enc,
            CreateFlsResolver()
        );

        var summaryAsc = await handler.Handle(
            new GetSalesActivitiesQuery(
                IncludeAllVisible: true,
                SortBy: "summary",
                SortDirection: "asc"
            ),
            CancellationToken.None
        );
        summaryAsc.IsSuccess.Should().BeTrue();
        summaryAsc
            .Value.Items.Select(x => x.Summary)
            .Should()
            .Equal("Alignment Sync", "Call Followup", "Proposal Review");

        var actorDesc = await handler.Handle(
            new GetSalesActivitiesQuery(
                AccountId: enc.Encrypt(accId),
                SortBy: "actorDisplaySnapshot",
                SortDirection: "desc"
            ),
            CancellationToken.None
        );
        actorDesc
            .Value.Items.Select(x => x.ActorDisplaySnapshot)
            .Should()
            .Equal("Zaid", "Hassan", "Amira");

        var occurredAsc = await handler.Handle(
            new GetSalesActivitiesQuery(
                AccountId: enc.Encrypt(accId),
                SortBy: "occurredAtUtc",
                SortDirection: "asc"
            ),
            CancellationToken.None
        );
        occurredAsc
            .Value.Items.Select(x => x.Summary)
            .Should()
            .Equal("Alignment Sync", "Proposal Review", "Call Followup");

        var unknownFallback = await handler.Handle(
            new GetSalesActivitiesQuery(
                IncludeAllVisible: true,
                SortBy: "bodyText",
                SortDirection: "asc"
            ),
            CancellationToken.None
        );
        unknownFallback
            .Value.Items.Select(x => x.Summary)
            .Should()
            .Equal("Call Followup", "Proposal Review", "Alignment Sync");
    }

    [Fact]
    public async Task GetAccountsQuery_CountSortUsesD4VisibilityOnly_AndRepositoryClampsInvalidPaging()
    {
        var caller = CreateCaller("crm.accounts.read");
        await using var db = CreateInMemoryContext(caller);
        var enc = CreateStrictEncryptor();
        var otherRepId = Guid.NewGuid();
        var baseTime = new DateTime(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc);

        var contactAlpha = Guid.NewGuid();
        var contactBravo = Guid.NewGuid();
        var contactCharlie = Guid.NewGuid();

        var accA = new CrmAccountContactRef
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000102"),
            TenantId = _tenantId,
            OwnerUserId = _callerUserId,
            CanonicalContactId = contactAlpha,
            CommercialTierCode = "Standard",
        };
        var accB = new CrmAccountContactRef
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000103"),
            TenantId = _tenantId,
            OwnerUserId = _callerUserId,
            CanonicalContactId = contactBravo,
            CommercialTierCode = "Standard",
        };
        var accC = new CrmAccountContactRef
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000101"),
            TenantId = _tenantId,
            OwnerUserId = _callerUserId,
            CanonicalContactId = contactCharlie,
            CommercialTierCode = "Standard",
        };
        db.AccountContactRefs.AddRange(accA, accB, accC);

        // 1 visible contact on accB; 3 hidden colleague contacts on accA.
        db.PersonContactRefs.AddRange(
            new CrmPersonContactRef
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OwnerUserId = _callerUserId,
                PersonContactId = Guid.NewGuid(),
                PrimaryAccountId = accB.Id,
            },
            new CrmPersonContactRef
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OwnerUserId = otherRepId,
                PersonContactId = Guid.NewGuid(),
                PrimaryAccountId = accA.Id,
            },
            new CrmPersonContactRef
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OwnerUserId = otherRepId,
                PersonContactId = Guid.NewGuid(),
                PrimaryAccountId = accA.Id,
            },
            new CrmPersonContactRef
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OwnerUserId = otherRepId,
                PersonContactId = Guid.NewGuid(),
                PrimaryAccountId = accA.Id,
            }
        );

        // 1 visible opportunity on accB; 4 hidden colleague opportunities on accA.
        db.Opportunities.AddRange(
            new CrmOpportunity
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OwnerUserId = _callerUserId,
                AccountId = accB.Id,
                Title = "Visible Opp",
                StageKey = "default.discovery",
                StageLabelEnSnapshot = "Discovery",
                Status = OpportunityStatus.Open,
            },
            new CrmOpportunity
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OwnerUserId = otherRepId,
                AccountId = accA.Id,
                Title = "Hidden Opp 1",
                StageKey = "default.discovery",
                StageLabelEnSnapshot = "Discovery",
                Status = OpportunityStatus.Open,
            },
            new CrmOpportunity
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OwnerUserId = otherRepId,
                AccountId = accA.Id,
                Title = "Hidden Opp 2",
                StageKey = "default.discovery",
                StageLabelEnSnapshot = "Discovery",
                Status = OpportunityStatus.Open,
            },
            new CrmOpportunity
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OwnerUserId = otherRepId,
                AccountId = accA.Id,
                Title = "Hidden Opp 3",
                StageKey = "default.discovery",
                StageLabelEnSnapshot = "Discovery",
                Status = OpportunityStatus.Open,
            },
            new CrmOpportunity
            {
                Id = Guid.NewGuid(),
                TenantId = _tenantId,
                OwnerUserId = otherRepId,
                AccountId = accA.Id,
                Title = "Hidden Opp 4",
                StageKey = "default.discovery",
                StageLabelEnSnapshot = "Discovery",
                Status = OpportunityStatus.Open,
            }
        );
        await db.SaveChangesAsync();

        accC.CreatedAt = baseTime.AddDays(3);
        accB.CreatedAt = baseTime.AddDays(2);
        accA.CreatedAt = baseTime.AddDays(1);
        await db.SaveChangesAsync();

        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        contactRead
            .GetContactSummariesAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new Dictionary<Guid, CrmContactMaskedSummaryDto>
                {
                    [contactAlpha] = new(contactAlpha, "Alpha Hidden", null, "Organization", true),
                    [contactBravo] = new(contactBravo, "Bravo Visible", null, "Organization", true),
                    [contactCharlie] = new(contactCharlie, "Charlie Empty", null, "Organization", true),
                }
            );

        var accountRepo = new CrmAccountContactRefRepository(db);
        var handler = new GetAccountsQueryHandler(
            accountRepo,
            new CrmPersonContactRefRepository(db),
            new CrmOpportunityRepository(db),
            new CrmRecordVisibilityPolicy(db),
            caller,
            enc,
            contactRead
        );

        var contactsDesc = await handler.Handle(
            new GetAccountsQuery(SortBy: "linkedContactsCount", SortDirection: "desc"),
            CancellationToken.None
        );
        contactsDesc.IsSuccess.Should().BeTrue();
        contactsDesc
            .Value.Items.Select(x => x.ContactLegalNameEn)
            .Should()
            .Equal("Bravo Visible", "Charlie Empty", "Alpha Hidden");
        contactsDesc.Value.Items.Select(x => x.LinkedContactsCount).Should().Equal(1, 0, 0);

        var contactsAsc = await handler.Handle(
            new GetAccountsQuery(SortBy: "linkedContactsCount", SortDirection: "asc"),
            CancellationToken.None
        );
        contactsAsc
            .Value.Items.Select(x => x.ContactLegalNameEn)
            .Should()
            .Equal("Charlie Empty", "Alpha Hidden", "Bravo Visible");

        var oppsDesc = await handler.Handle(
            new GetAccountsQuery(SortBy: "activeOpportunitiesCount", SortDirection: "desc"),
            CancellationToken.None
        );
        oppsDesc
            .Value.Items.Select(x => x.ContactLegalNameEn)
            .Should()
            .Equal("Bravo Visible", "Charlie Empty", "Alpha Hidden");
        oppsDesc.Value.Items.Select(x => x.ActiveOpportunitiesCount).Should().Equal(1, 0, 0);

        var oppsAsc = await handler.Handle(
            new GetAccountsQuery(SortBy: "activeOpportunitiesCount", SortDirection: "asc"),
            CancellationToken.None
        );
        oppsAsc
            .Value.Items.Select(x => x.ContactLegalNameEn)
            .Should()
            .Equal("Charlie Empty", "Alpha Hidden", "Bravo Visible");

        // Direct repository call with invalid page/pageSize must clamp pageSize to 1 and fall back to CreatedAt DESC (never unscoped child counts).
        var (clampedItems, totalCount) = await accountRepo.GetPagedAsync(
            page: 0,
            pageSize: 0,
            visibilityFilter: null,
            search: null,
            tierCode: null,
            sortBy: "linkedContactsCount",
            sortDirection: "desc",
            ct: CancellationToken.None
        );
        totalCount.Should().Be(3);
        clampedItems.Should().ContainSingle();
        clampedItems[0].Id.Should().Be(accC.Id);
    }
}
