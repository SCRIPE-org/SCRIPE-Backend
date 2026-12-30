using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using Core.Infrastructure.Database;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Leads;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.DataExchange;
using CRM.Infrastructure.Persistence;
using CRM.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace CRM.Application.Tests.DataExchange;

public sealed class CrmProvidersHardeningTests
{
    private static ICurrentUser CreateActor(Guid tenantId, Guid? userId = null)
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(userId ?? Guid.NewGuid());
        currentUser.TenantId.Returns(tenantId);
        currentUser.ContextTenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.IsAuthenticated.Returns(true);
        currentUser.IsSuperUser.Returns(true);
        return currentUser;
    }

    private static IRestrictedFieldsResolver CreateEmptyFls()
    {
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        return fls;
    }

    private static PostgreSqlCRMDbContext CreateCrmDb(
        Guid tenantId,
        ICurrentUser? currentUser = null
    )
    {
        var actor = currentUser ?? CreateActor(tenantId);

        var options = new DbContextOptionsBuilder<PostgreSqlCRMDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        return new PostgreSqlCRMDbContext(
            options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            actor
        );
    }

    private static DataExchangeExecutionContext CreateContext(
        Guid tenantId,
        DataExchangeImportMode mode,
        IEnumerable<string> mappedFields,
        Guid? actorUserId = null
    ) =>
        new(
            TenantId: tenantId,
            ActorUserId: actorUserId ?? Guid.NewGuid(),
            JobId: Guid.NewGuid(),
            Mode: mode,
            MappedFields: mappedFields.ToHashSet(StringComparer.OrdinalIgnoreCase),
            OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
            AllowCreateMissingLookups: false,
            TimeZoneId: null,
            CancellationToken: CancellationToken.None
        );

    [Fact]
    public async Task CrmAccountProvider_UpdateAndDuplicateInsert_NeverCallEnsureContactsBatch_AndSupportPartialUpdate()
    {
        var tenantId = Guid.NewGuid();
        var actor = CreateActor(tenantId);
        await using var db = CreateCrmDb(tenantId, actor);

        var existingContactId = Guid.NewGuid();
        var existingAccount = new CrmAccountContactRef
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            CanonicalContactId = existingContactId,
            CommercialTierCode = "Standard",
            PreferredCurrencyCode = "EGP",
            OwnerUserId = actor.Id!.Value,
        };
        db.AccountContactRefs.Add(existingAccount);
        await db.SaveChangesAsync();

        var contactWrite = Substitute.For<ICrmContactDirectoryWriteFacade>();
        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        contactRead
            .ResolveContactIdsBatchAsync(
                "Organization",
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new CrmContactBatchMatchResult(
                    new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Al Ahly SC"] = existingContactId,
                    },
                    new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                )
            );

        var provider = new CrmAccountDataExchangeProvider(
            db,
            contactRead,
            contactWrite,
            actor,
            new CrmRecordVisibilityPolicy(db),
            CreateEmptyFls()
        );

        // 1. Duplicate Insert fails BEFORE EnsureContactsBatchAsync
        var dupInsertCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Insert,
            ["OrganizationNameEn", "CommercialTierCode"],
            actor.Id
        );
        var dupRow = new DataExchangeRowPayload(
            "Accounts",
            2,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["OrganizationNameEn"] = "Al Ahly SC",
                ["CommercialTierCode"] = "Gold",
            },
            new Dictionary<string, Guid>()
        );
        var dupRes = await provider.ExecuteChunkAsync([dupRow], dupInsertCtx);
        dupRes.Outcomes[0].Success.Should().BeFalse();
        dupRes.Outcomes[0].ErrorCode.Should().Be("DUPLICATE_ACCOUNT");
        await contactWrite.DidNotReceiveWithAnyArgs().EnsureContactsBatchAsync(default!, default);

        // 2. Partial Update via ExternalKey without OrganizationNameEn updates tier & OrganizationNameAr
        var updateCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Update,
            ["ExternalKey", "CommercialTierCode", "OrganizationNameAr"],
            actor.Id
        );
        var updateRow = new DataExchangeRowPayload(
            "Accounts",
            2,
            "ACC-EXT-1",
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["ExternalKey"] = "ACC-EXT-1",
                ["CommercialTierCode"] = "Enterprise",
                ["OrganizationNameAr"] = "النادي الأهلي",
            },
            new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
            {
                ["ExternalKey"] = existingAccount.Id,
            }
        );

        (await provider.ValidateRowAsync(updateRow, updateCtx)).Should().BeEmpty();
        var updRes = await provider.ExecuteChunkAsync([updateRow], updateCtx);
        updRes.Outcomes[0].Success.Should().BeTrue();
        await contactWrite.DidNotReceiveWithAnyArgs().EnsureContactsBatchAsync(default!, default);
        await contactWrite
            .Received(1)
            .UpdateContactsBatchAsync(
                Arg.Is<IReadOnlyList<BatchContactUpdateRequestItem>>(l =>
                    l.Count == 1
                    && l[0].ContactId == existingContactId
                    && l[0].LegalNameAr == "النادي الأهلي"
                ),
                Arg.Any<CancellationToken>()
            );
        (await db.AccountContactRefs.SingleAsync(a => a.Id == existingAccount.Id))
            .CommercialTierCode.Should()
            .Be("Enterprise");
    }

    [Fact]
    public async Task CrmLeadProvider_PreservesBlankSource_GuardsQualificationStatus_CountsUnconverted_AndExcludesRestrictedSearch()
    {
        var tenantId = Guid.NewGuid();
        var actor = CreateActor(tenantId);
        await using var db = CreateCrmDb(tenantId, actor);

        var activeLead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Title = "Sponsorship Lead",
            Email = "vip@sponsor.test",
            Source = "Referral",
            Status = LeadStatus.New,
            OwnerUserId = actor.Id!.Value,
        };
        var convertedLead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Title = "Already Converted",
            Email = "converted@sponsor.test",
            Source = "Website",
            Status = LeadStatus.Converted,
            OwnerUserId = actor.Id!.Value,
        };
        db.Leads.AddRange(activeLead, convertedLead);
        await db.SaveChangesAsync();

        var provider = new CrmLeadDataExchangeProvider(
            db,
            actor,
            new CrmRecordVisibilityPolicy(db),
            CreateEmptyFls()
        );

        // Only active un-converted leads count toward CRM.MaxLeads
        (await provider.GetCurrentUsageCountAsync(tenantId))
            .Should()
            .Be(1);

        // Conflicting Status=Disqualified + QualificationDecision=Qualified rejected
        var conflictCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Update,
            ["ExternalKey", "Status", "QualificationDecision"],
            actor.Id
        );
        var conflictRow = new DataExchangeRowPayload(
            "Leads",
            2,
            "LEAD-1",
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["ExternalKey"] = "LEAD-1",
                ["Status"] = "Disqualified",
                ["QualificationDecision"] = "Qualified",
            },
            new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
            {
                ["ExternalKey"] = activeLead.Id,
            }
        );
        (await provider.ValidateRowAsync(conflictRow, conflictCtx))
            .Should()
            .Contain(e => e.ErrorCode == "CONFLICTING_QUALIFICATION_STATE");

        // Update via ExternalKey with blank Source preserves existing Source="Referral"
        var updateCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Update,
            ["ExternalKey", "Source", "QualificationDecision"],
            actor.Id
        );
        var updateRow = new DataExchangeRowPayload(
            "Leads",
            2,
            "LEAD-1",
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["ExternalKey"] = "LEAD-1",
                ["Source"] = "",
                ["QualificationDecision"] = "Qualified",
            },
            new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
            {
                ["ExternalKey"] = activeLead.Id,
            }
        );
        var updRes = await provider.ExecuteChunkAsync([updateRow], updateCtx);
        updRes.Outcomes[0].Success.Should().BeTrue();
        var reloaded = await db.Leads.SingleAsync(l => l.Id == activeLead.Id);
        reloaded.Source.Should().Be("Referral");
        reloaded.Status.Should().Be(LeadStatus.Qualified);

        // Restricted Email excluded from Search oracle
        var leaked = new List<IReadOnlyDictionary<string, string?>>();
        await foreach (
            var r in provider.ExportRowsAsync(
                new DataExchangeExportQuery(
                    TenantId: tenantId,
                    Search: "vip@sponsor.test",
                    SelectedColumns: ["Id", "Title", "Email"],
                    Filters: null,
                    RestrictedFields: new HashSet<string>(
                        ["Email"],
                        StringComparer.OrdinalIgnoreCase
                    )
                )
            )
        )
        {
            leaked.Add(r);
        }
        leaked.Should().BeEmpty();
    }

    [Fact]
    public async Task CrmOpportunityAndActivityProviders_SupportCustomPipeline_PartialUpdate_FeatureGate_AndRejectFailedExplicitParent()
    {
        var tenantId = Guid.NewGuid();
        var actor = CreateActor(tenantId);
        await using var db = CreateCrmDb(tenantId, actor);

        var customPipelineId = Guid.NewGuid();
        var customPipeline = new CrmPipeline
        {
            Id = customPipelineId,
            TenantId = tenantId,
            Key = "custom",
            NameEn = "Enterprise Sponsorships",
            NameAr = "رعايات الشركات",
            IsDefault = false,
            Stages =
            [
                new CrmPipelineStage
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PipelineId = customPipelineId,
                    StageKey = "custom.discovery",
                    LabelEn = "Discovery",
                    LabelAr = "استكشاف",
                    SortOrder = 1,
                    ProbabilityPercent = 20,
                },
            ],
        };
        db.Pipelines.Add(customPipeline);

        var defaultPipelineId = Guid.NewGuid();
        var defaultPipeline = new CrmPipeline
        {
            Id = defaultPipelineId,
            TenantId = tenantId,
            Key = "default",
            NameEn = "Default",
            IsDefault = true,
            Stages =
            [
                new CrmPipelineStage
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PipelineId = defaultPipelineId,
                    StageKey = "default.discovery",
                    LabelEn = "Default Discovery",
                    SortOrder = 1,
                    ProbabilityPercent = 10,
                },
            ],
        };
        db.Pipelines.Add(defaultPipeline);

        var account = new CrmAccountContactRef
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            CanonicalContactId = Guid.NewGuid(),
            OwnerUserId = actor.Id!.Value,
        };
        db.AccountContactRefs.Add(account);
        await db.SaveChangesAsync();

        var pipelineRepo = Substitute.For<ICrmPipelineRepository>();
        pipelineRepo
            .EnsureDefaultPipelineAsync(Arg.Any<CancellationToken>())
            .Returns(defaultPipeline);
        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        var features = Substitute.For<IFeatureChecker>();
        features
            .IsEnabledAsync(tenantId, "CRM.Pipelines.Custom", Arg.Any<CancellationToken>())
            .Returns(true);
        features
            .IsEnabledAsync(tenantId, "CRM.Activities.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);

        var visibilityPolicy = new CrmRecordVisibilityPolicy(db);
        var emptyFls = CreateEmptyFls();
        var oppProvider = new CrmOpportunityDataExchangeProvider(
            db,
            pipelineRepo,
            contactRead,
            features,
            actor,
            visibilityPolicy,
            emptyFls
        );
        var oppInsertCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Insert,
            ["Title", "Account", "StageKey", "EstimatedAmount"],
            actor.Id
        );
        var oppInsertRow = new DataExchangeRowPayload(
            "Opps",
            2,
            "OPP-1",
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Title"] = "Kit Deal 2027",
                ["Account"] = "Ahly",
                ["StageKey"] = "custom.discovery",
                ["EstimatedAmount"] = "500000",
            },
            new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
            {
                ["Account"] = account.Id,
            }
        );
        var oppRes = await oppProvider.ExecuteChunkAsync([oppInsertRow], oppInsertCtx);
        oppRes.Outcomes[0].Success.Should().BeTrue();
        var oppId = oppRes.Outcomes[0].EntityId!.Value;
        (await db.Opportunities.SingleAsync(o => o.Id == oppId))
            .PipelineId.Should()
            .Be(customPipelineId);

        // Partial Opportunity Update without Title via ExternalKey
        var oppUpdCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Update,
            ["ExternalKey", "EstimatedAmount"],
            actor.Id
        );
        var oppUpdRow = new DataExchangeRowPayload(
            "Opps",
            2,
            "OPP-1",
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["ExternalKey"] = "OPP-1",
                ["EstimatedAmount"] = "750000",
            },
            new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
            {
                ["ExternalKey"] = oppId,
            }
        );
        var oppUpdRes = await oppProvider.ExecuteChunkAsync([oppUpdRow], oppUpdCtx);
        oppUpdRes.Outcomes[0].Success.Should().BeTrue();
        (await db.Opportunities.SingleAsync(o => o.Id == oppId))
            .EstimatedAmount.Should()
            .Be(750000m);

        // Activity provider gates on CRM.Activities.Enabled & rejects failed explicit Lead lookup even if Account resolved
        var actProvider = new CrmActivityDataExchangeProvider(
            db,
            contactRead,
            features,
            actor,
            visibilityPolicy,
            emptyFls
        );
        (await actProvider.GetDescriptorAsync(tenantId))
            .RequiredFeatureKey.Should()
            .Be("CRM.Activities.Enabled");

        var actCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Insert,
            ["ActivityKind", "Summary", "Account", "Lead"],
            actor.Id
        );
        var actBadParentRow = new DataExchangeRowPayload(
            "Activities",
            2,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["ActivityKind"] = "CallLog",
                ["Summary"] = "Intro Call",
                ["Account"] = "Valid Account",
                ["Lead"] = "nonexistent@lead.test",
            },
            new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
            {
                ["Account"] = account.Id,
            }
        );
        var actRes = await actProvider.ExecuteChunkAsync([actBadParentRow], actCtx);
        actRes.Outcomes[0].Success.Should().BeFalse();
        actRes.Outcomes[0].ErrorCode.Should().Be("LOOKUP_NOT_FOUND");
    }

    [Fact]
    public async Task CreateLeadCommandHandler_EnforcesQuotaCounterReservation_WhenInjected()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);
        currentUser.Id.Returns(userId);
        currentUser.IsAuthenticated.Returns(true);
        currentUser.HasPermission("crm.leads.create").Returns(true);

        var leadRepo = Substitute.For<ICrmLeadRepository>();
        var uow = Substitute.For<ICRMUnitOfWork>();
        var idemp = Substitute.For<ICrmIdempotencyStore>();
        var visibility = Substitute.For<ICrmRecordVisibilityPolicy>();
        var idEnc = Substitute.For<IIdEncryptionService>();
        var fls = Substitute.For<IRestrictedFieldsResolver>();

        var features = Substitute.For<IFeatureChecker>();
        features.GetLimitAsync(tenantId, "CRM.MaxLeads", Arg.Any<CancellationToken>()).Returns(5);

        var quota = Substitute.For<IQuotaCounterService>();
        quota
            .TryReserveSlotAsync(tenantId, QuotaResourceTypes.CrmLead, Arg.Any<CancellationToken>())
            .Returns(false);

        var handler = new CreateLeadCommandHandler(
            leadRepo,
            uow,
            idemp,
            currentUser,
            visibility,
            idEnc,
            fls,
            featureChecker: features,
            quotaCounterService: quota
        );

        var result = await handler.Handle(
            new CreateLeadCommand(
                Title: "Quota Blocked Lead",
                Email: "lead@test.com",
                Source: "Website",
                IdempotencyKey: "idem-quota-1"
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        await leadRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task CrmLookupAndProviders_ResolveMixedCaseAcronymsFromLowercase_AndScalePast2000ViaBatchContactResolution()
    {
        var tenantId = Guid.NewGuid();
        var actor = CreateActor(tenantId);
        await using var db = CreateCrmDb(tenantId, actor);

        var lead = new CrmLead
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Title = "Stadium LED Sponsorship",
            Email = "VIP.Sponsor@AlAhly.com",
            Source = "Website",
            Status = LeadStatus.New,
            OwnerUserId = actor.Id!.Value,
            CreatedAt = DateTime.UtcNow,
        };
        var opportunity = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Title = "Al-Ahly FC Broadcast Deal",
            StageKey = "prospecting",
            StageLabelEnSnapshot = "Prospecting",
            StageLabelArSnapshot = "استكشاف",
            Status = OpportunityStatus.Open,
            EstimatedAmount = 100_000m,
            OwnerUserId = actor.Id!.Value,
            CreatedAt = DateTime.UtcNow,
        };
        db.Leads.Add(lead);
        db.Opportunities.Add(opportunity);

        var targetAccContactId = Guid.NewGuid();
        var targetConContactId = Guid.NewGuid();
        var baseTime = DateTime.UtcNow.AddDays(-5);
        for (var i = 0; i < 2050; i++)
        {
            var accContactId = i == 2049 ? targetAccContactId : Guid.NewGuid();
            db.AccountContactRefs.Add(
                new CrmAccountContactRef
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CanonicalContactId = accContactId,
                    CommercialTierCode = "Gold",
                    IsActive = true,
                    OwnerUserId = actor.Id!.Value,
                    CreatedAt = baseTime.AddMinutes(i == 2049 ? -10 : i),
                }
            );

            var conContactId = i == 2049 ? targetConContactId : Guid.NewGuid();
            db.PersonContactRefs.Add(
                new CrmPersonContactRef
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PersonContactId = conContactId,
                    IsActive = true,
                    OwnerUserId = actor.Id!.Value,
                    CreatedAt = baseTime.AddMinutes(i == 2049 ? -10 : i),
                }
            );
        }
        await db.SaveChangesAsync();

        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        contactRead
            .ResolveContactIdsBatchAsync(
                "Organization",
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new CrmContactBatchMatchResult(
                    new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Target Beyond 2000 FC"] = targetAccContactId,
                    },
                    new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                )
            );
        contactRead
            .ResolveContactIdsBatchAsync(
                "Person",
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new CrmContactBatchMatchResult(
                    new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Dr. VIP Contact"] = targetConContactId,
                    },
                    new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["vip@beyond2000.test"] = targetConContactId,
                    }
                )
            );
        contactRead
            .GetContactSummariesBatchAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
            {
                IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto> map = new Dictionary<
                    Guid,
                    CrmContactMaskedSummaryDto
                >
                {
                    [targetAccContactId] = new(
                        targetAccContactId,
                        "Target Beyond 2000 FC",
                        null,
                        "Organization",
                        true
                    ),
                    [targetConContactId] = new(
                        targetConContactId,
                        "Dr. VIP Contact",
                        null,
                        "Person",
                        true
                    ),
                };
                return Task.FromResult(map);
            });
        contactRead
            .GetContactPointsBatchAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_ =>
            {
                IReadOnlyDictionary<Guid, IReadOnlyList<CrmContactPointDto>> map = new Dictionary<
                    Guid,
                    IReadOnlyList<CrmContactPointDto>
                >
                {
                    [targetConContactId] =
                    [
                        new(
                            Guid.NewGuid(),
                            targetConContactId,
                            "Email",
                            "vip@beyond2000.test",
                            true,
                            true
                        ),
                    ],
                };
                return Task.FromResult(map);
            });

        var visibilityPolicy = new CrmRecordVisibilityPolicy(db);
        var lookupProvider = new CrmEntityLookupProvider(
            db,
            contactRead,
            fls,
            actor,
            visibilityPolicy
        );
        var scope = EntityLookupScope.ForTenants([tenantId]);

        var leadLookups = await lookupProvider.ResolveByNaturalKeysBatchAsync(
            "crm.lead",
            ["  stadium led sponsorship  ", "  vip.sponsor@alahly.com  "],
            scope,
            CancellationToken.None
        );
        leadLookups.Should().ContainKey("stadium led sponsorship");
        leadLookups["stadium led sponsorship"].Item.Id.Should().Be(lead.Id);
        leadLookups.Should().ContainKey("vip.sponsor@alahly.com");
        leadLookups["vip.sponsor@alahly.com"].Item.Id.Should().Be(lead.Id);

        var oppLookups = await lookupProvider.ResolveByNaturalKeysBatchAsync(
            "crm.opportunity",
            ["  al-ahly fc broadcast deal  "],
            scope,
            CancellationToken.None
        );
        oppLookups.Should().ContainKey("al-ahly fc broadcast deal");
        oppLookups["al-ahly fc broadcast deal"].Item.Id.Should().Be(opportunity.Id);

        var accLookups = await lookupProvider.ResolveByNaturalKeysBatchAsync(
            "crm.account",
            ["  target beyond 2000 fc  "],
            scope,
            CancellationToken.None
        );
        accLookups.Should().ContainKey("target beyond 2000 fc");
        accLookups["target beyond 2000 fc"]
            .Item.Id.Should()
            .Be(
                (
                    await db
                        .AccountContactRefs.AsNoTracking()
                        .SingleAsync(a => a.CanonicalContactId == targetAccContactId)
                ).Id
            );

        var conLookups = await lookupProvider.ResolveByNaturalKeysBatchAsync(
            "crm.contact",
            ["  VIP@BEYOND2000.TEST  ", "  dr. vip contact  "],
            scope,
            CancellationToken.None
        );
        var expectedConId = (
            await db
                .PersonContactRefs.AsNoTracking()
                .SingleAsync(c => c.PersonContactId == targetConContactId)
        ).Id;
        conLookups["VIP@BEYOND2000.TEST"].Item.Id.Should().Be(expectedConId);
        conLookups["dr. vip contact"].Item.Id.Should().Be(expectedConId);

        // Update by lowercased Email/Title against mixed-case DB records
        var leadProvider = new CrmLeadDataExchangeProvider(db, actor, visibilityPolicy, fls);
        var leadUpdCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Update,
            ["Email", "Source"],
            actor.Id
        );
        var leadUpdRes = await leadProvider.ExecuteChunkAsync(
            [
                new DataExchangeRowPayload(
                    "Leads",
                    2,
                    null,
                    new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Email"] = "vip.sponsor@alahly.com",
                        ["Source"] = "Referral",
                    },
                    new()
                ),
            ],
            leadUpdCtx
        );
        leadUpdRes.Outcomes[0].Success.Should().BeTrue();
        (await db.Leads.AsNoTracking().SingleAsync(l => l.Id == lead.Id))
            .Source.Should()
            .Be("Referral");

        var pipelineRepo = Substitute.For<ICrmPipelineRepository>();
        pipelineRepo
            .EnsureDefaultPipelineAsync(Arg.Any<CancellationToken>())
            .Returns(
                new CrmPipeline
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    NameEn = "Default",
                    IsDefault = true,
                    Stages =
                    [
                        new CrmPipelineStage
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            StageKey = "default.proposal",
                            LabelEn = "Proposal",
                            SortOrder = 1,
                        },
                    ],
                }
            );
        var oppProvider = new CrmOpportunityDataExchangeProvider(
            db,
            pipelineRepo,
            contactRead,
            null,
            actor,
            visibilityPolicy,
            fls
        );
        var oppUpdCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Update,
            ["Title", "EstimatedAmount"],
            actor.Id
        );
        var oppUpdRes = await oppProvider.ExecuteChunkAsync(
            [
                new DataExchangeRowPayload(
                    "Opportunities",
                    2,
                    null,
                    new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Title"] = "  al-ahly fc broadcast deal  ",
                        ["EstimatedAmount"] = "250000",
                    },
                    new()
                ),
            ],
            oppUpdCtx
        );
        oppUpdRes.Outcomes[0].Success.Should().BeTrue();
        (await db.Opportunities.AsNoTracking().SingleAsync(o => o.Id == opportunity.Id))
            .EstimatedAmount.Should()
            .Be(250_000m);
    }
}
