using ClosedXML.Excel;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Services;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using CRM.Application;
using CRM.Infrastructure.DataExchange;
using CRM.Infrastructure.Persistence;
using CRM.Infrastructure.Persistence.Repositories;
using CRM.Infrastructure.Services;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Enums;
using DataTransfer.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Contacts.Infrastructure.Persistence;
using Contacts.Infrastructure.Services;

namespace DataTransfer.Application.Tests;

/// <summary>
/// Unmocked end-to-end integration tests for the 5-entity CRM Data Exchange pipeline
/// (<c>crm.account</c>, <c>crm.contact</c>, <c>crm.lead</c>, <c>crm.opportunity</c>, <c>crm.activity</c>)
/// through real <see cref="DataExchangeOrchestrator"/>, <see cref="EntityLookupRegistry"/>,
/// <see cref="CrmEntityLookupProvider"/>, real <see cref="CRMDbContext"/>, and real <see cref="ContactsDbContext"/>.
/// </summary>
public sealed class CrmMultiSheetEndToEndTests
{
    [Fact]
    public async Task ExecuteImportAsync_FiveSheetCrmWorkbook_OutOfOrder_ResolvesCrossSheetLookupsAndCascadeDefersFailedParents()
    {
        var tenantId = Guid.NewGuid();
        var harness = BuildRealCrmHarness(tenantId);

        using var wbStream = BuildFiveSheetReverseOrderWorkbook();
        var inspect = await harness.Orchestrator.InspectUploadAsync(
            "crm.account",
            wbStream,
            "crm-5-sheet-migration.xlsx",
            multiSheet: true
        );
        inspect.IsSuccess.Should().BeTrue(inspect.Error?.Message);
        inspect.Value.Sheets.Should().HaveCount(5);
        inspect
            .Value.Sheets.ToDictionary(s => s.SheetName, s => s.SuggestedEntityKey)
            .Should()
            .BeEquivalentTo(
                new Dictionary<string, string>
                {
                    ["Activities"] = "crm.activity",
                    ["Opportunities"] = "crm.opportunity",
                    ["Leads"] = "crm.lead",
                    ["Contacts"] = "crm.contact",
                    ["Accounts"] = "crm.account",
                }
            );

        // Intentionally submit sheet mappings in reverse topological order:
        // Activities -> Opportunities -> Leads -> Contacts -> Accounts
        var sheetMappings = BuildMappingsInSheetOrder(
            inspect.Value.Sheets,
            ["Activities", "Opportunities", "Leads", "Contacts", "Accounts"],
            DataExchangeImportMode.Upsert
        );

        // 1. Pre-flight DryRun must sort topologically without false LOOKUP_NOT_FOUND errors
        var dryRun = await harness.Orchestrator.DryRunAsync(
            new DataExchangeDryRunRequestDto(
                UploadId: inspect.Value.UploadId,
                Format: "xlsx",
                EntityKey: "crm.account",
                IsMultiSheet: true,
                Mode: DataExchangeImportMode.Upsert,
                OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: null,
                Mappings: null,
                SheetMappings: sheetMappings
            )
        );
        dryRun.IsSuccess.Should().BeTrue(dryRun.Error?.Message);
        dryRun.Value.QuotaPassed.Should().BeTrue();
        var dryOrder = dryRun.Value.SheetSummaries.Select(s => s.EntityKey).ToList();
        dryOrder
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToArray()
            .Should()
            .Equal(["crm.account", "crm.activity", "crm.contact", "crm.lead", "crm.opportunity"]);
        dryOrder.IndexOf("crm.account").Should().BeLessThan(dryOrder.IndexOf("crm.contact"));
        dryOrder.IndexOf("crm.account").Should().BeLessThan(dryOrder.IndexOf("crm.opportunity"));
        dryOrder.IndexOf("crm.lead").Should().BeLessThan(dryOrder.IndexOf("crm.opportunity"));
        dryOrder.IndexOf("crm.opportunity").Should().BeLessThan(dryOrder.IndexOf("crm.activity"));
        dryRun.Value.SampleErrors.Should().NotContain(e => e.ErrorCode == "LOOKUP_NOT_FOUND");
        // Only the 2 invalid parent rows fail dry-run (Bad Account Co invalid email + Bad Lead invalid email)
        dryRun.Value.InvalidRows.Should().Be(2);

        // 2. Execute the full 5-sheet workbook synchronously
        var execute = await harness.Orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                UploadId: inspect.Value.UploadId,
                Format: "xlsx",
                OriginalFileName: "crm-5-sheet-migration.xlsx",
                EntityKey: "crm.account",
                IsMultiSheet: true,
                Mode: DataExchangeImportMode.Upsert,
                OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: null,
                Mappings: null,
                SheetMappings: sheetMappings
            )
        );

        execute.IsSuccess.Should().BeTrue(execute.Error?.Message);
        execute.Value.Status.Should().Be(DataTransferJobStatus.CompletedWithErrors);
        // Valid: 2 accounts + 2 contacts + 1 lead + 2 opportunities + 2 activities = 9
        execute.Value.CommittedRows.Should().Be(9);
        execute.Value.CreatedRows.Should().Be(9);
        // Rejected: 1 bad account + 1 bad contact (cascade) + 1 bad lead + 1 bad opp (cascade) + 2 bad activities (cascade) = 6
        execute.Value.CascadeDeferredRows.Should().Be(4);
        execute.Value.RejectedRows.Should().Be(6);
        execute.Value.HasRejectedWorkbook.Should().BeTrue();

        // 3. Assert persisted cross-entity FK links in CRMDbContext & ContactsDbContext
        var acc1 = await harness
            .CrmDb.AccountContactRefs.AsNoTracking()
            .SingleAsync(a => a.CommercialTierCode == "Gold");
        var acc2 = await harness
            .CrmDb.AccountContactRefs.AsNoTracking()
            .SingleAsync(a => a.CommercialTierCode == "Platinum");

        var validLead = await harness.CrmDb.Leads.AsNoTracking().SingleAsync();
        validLead.Title.Should().Be("Academy Expansion Lead");
        validLead.Email.Should().Be("tariq@hilal.sa");

        var opportunities = await harness
            .CrmDb.Opportunities.AsNoTracking()
            .OrderBy(o => o.Title)
            .ToListAsync();
        opportunities.Should().HaveCount(2);

        // Opp-1 linked Account by ExternalKey "ACC-1" and Lead by case/whitespace-tolerant secondary key Title
        var opp1 = opportunities.Single(o => o.Title == "Pitch Floodlights Deal");
        opp1.AccountId.Should().Be(acc1.Id);
        opp1.LeadId.Should().Be(validLead.Id);

        // Opp-2 linked Account by Arabic OrganizationNameAr and Lead by uppercase Email
        var opp2 = opportunities.Single(o => o.Title == "VIP Box Renewal");
        opp2.AccountId.Should().Be(acc2.Id);
        opp2.LeadId.Should().Be(validLead.Id);

        var activities = await harness
            .CrmDb.SalesActivities.AsNoTracking()
            .OrderBy(a => a.Summary)
            .ToListAsync();
        activities.Should().HaveCount(2);

        // Act-1 linked Account (lowercase OrganizationNameEn), Lead (trimmed lowercase Title), Opportunity (lowercase Title)
        var act1 = activities.Single(a => a.Summary == "Intro Call With Committee");
        act1.AccountId.Should().Be(acc1.Id);
        act1.LeadId.Should().Be(validLead.Id);
        act1.OpportunityId.Should().Be(opp1.Id);

        // Act-2 linked Account (Arabic OrganizationNameAr), Lead (lowercase ExternalKey), Opportunity (exact Title)
        var act2 = activities.Single(a => a.Summary == "Stadium Walkthrough Notes");
        act2.AccountId.Should().Be(acc2.Id);
        act2.LeadId.Should().Be(validLead.Id);
        act2.OpportunityId.Should().Be(opp2.Id);

        var contacts = await harness.CrmDb.PersonContactRefs.AsNoTracking().ToListAsync();
        contacts.Should().HaveCount(2);
        contacts
            .Select(c => c.PrimaryAccountId.GetValueOrDefault())
            .OrderBy(id => id)
            .ToArray()
            .Should()
            .Equal([.. new[] { acc1.Id, acc2.Id }.OrderBy(id => id)]);

        // 4. Download and inspect the rejected.xlsx artifact for cascade diagnostics
        var rejectedArtifact = await harness.Orchestrator.DownloadArtifactAsync(
            execute.Value.JobId,
            "rejected"
        );
        rejectedArtifact.IsSuccess.Should().BeTrue(rejectedArtifact.Error?.Message);
        using var rejMs = new MemoryStream();
        await rejectedArtifact.Value.Content.CopyToAsync(rejMs);
        rejMs.Position = 0;
        using var rejWb = new XLWorkbook(rejMs);

        var oppRej = rejWb.Worksheets.FirstOrDefault(w =>
            w.Name.StartsWith("Opportunities", StringComparison.OrdinalIgnoreCase)
        );
        oppRej.Should().NotBeNull();
        AssertSheetContainsDiagnostic(oppRej!, "PARENT_ROW_FAILED", "crm.lead:bad-email-address");

        var actRej = rejWb.Worksheets.FirstOrDefault(w =>
            w.Name.StartsWith("Activities", StringComparison.OrdinalIgnoreCase)
        );
        actRej.Should().NotBeNull();
        // Act-3 deferred by broken Account OrganizationNameEn, Act-4 deferred by broken Lead Title secondary key
        AssertSheetContainsDiagnostic(actRej!, "PARENT_ROW_FAILED", "crm.account:Bad Account Co");
        AssertSheetContainsDiagnostic(
            actRej!,
            "PARENT_ROW_FAILED",
            "crm.lead:Broken Lead Without Valid Email"
        );
    }

    [Fact]
    public async Task ExecuteImportAsync_FollowUpJob_ResolvesPreviouslyCommittedCrmParentsViaDbLookupAndSecondaryKeys()
    {
        var tenantId = Guid.NewGuid();
        var harness = BuildRealCrmHarness(tenantId);

        // Job 1: Seed Accounts, Contacts (with Arabic name), and Leads
        using var seedWb = BuildFollowUpSeedWorkbook();
        var seedInspect = await harness.Orchestrator.InspectUploadAsync(
            "crm.account",
            seedWb,
            "seed.xlsx",
            multiSheet: true
        );
        seedInspect.IsSuccess.Should().BeTrue(seedInspect.Error?.Message);

        var seedResult = await harness.Orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                UploadId: seedInspect.Value.UploadId,
                Format: "xlsx",
                OriginalFileName: "seed.xlsx",
                EntityKey: "crm.account",
                IsMultiSheet: true,
                Mode: DataExchangeImportMode.Upsert,
                OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: null,
                Mappings: null,
                SheetMappings: BuildMappingsInSheetOrder(
                    seedInspect.Value.Sheets,
                    ["Accounts", "Contacts", "Leads"],
                    DataExchangeImportMode.Upsert
                )
            )
        );
        seedResult.IsSuccess.Should().BeTrue(seedResult.Error?.Message);
        seedResult.Value.CommittedRows.Should().Be(3);

        // Job 2: Independent import referencing Job 1 records via DB lookup + ExternalLegacyKeyMaps (case-insensitive)
        using var followUpWb = BuildFollowUpChildWorkbook();
        var followInspect = await harness.Orchestrator.InspectUploadAsync(
            "crm.opportunity",
            followUpWb,
            "followup.xlsx",
            multiSheet: true
        );
        followInspect.IsSuccess.Should().BeTrue(followInspect.Error?.Message);

        var followResult = await harness.Orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                UploadId: followInspect.Value.UploadId,
                Format: "xlsx",
                OriginalFileName: "followup.xlsx",
                EntityKey: "crm.opportunity",
                IsMultiSheet: true,
                Mode: DataExchangeImportMode.Upsert,
                OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: null,
                Mappings: null,
                SheetMappings: BuildMappingsInSheetOrder(
                    followInspect.Value.Sheets,
                    ["Activities", "Opportunities"],
                    DataExchangeImportMode.Upsert
                )
            )
        );

        followResult.IsSuccess.Should().BeTrue(followResult.Error?.Message);
        followResult.Value.Status.Should().Be(DataTransferJobStatus.Completed);
        followResult.Value.CommittedRows.Should().Be(2);

        var account = await harness.CrmDb.AccountContactRefs.AsNoTracking().SingleAsync();
        var lead = await harness.CrmDb.Leads.AsNoTracking().SingleAsync();
        var opp = await harness.CrmDb.Opportunities.AsNoTracking().SingleAsync();
        var act = await harness.CrmDb.SalesActivities.AsNoTracking().SingleAsync();

        // Opportunity resolved Account via ExternalLegacyKeyMaps case-insensitive ("seed-acc-1" -> "SEED-ACC-1")
        // and Lead via DB secondary key Title ("  stadium led sponsorship  ")
        opp.AccountId.Should().Be(account.Id);
        opp.LeadId.Should().Be(lead.Id);

        // Activity resolved Account via trimmed lowercase OrganizationNameEn in DB lookup, Lead via Title, and Opportunity from session
        act.AccountId.Should().Be(account.Id);
        act.LeadId.Should().Be(lead.Id);
        act.OpportunityId.Should().Be(opp.Id);

        // Verify CrmEntityLookupProvider resolves seeded Contact via both FullNameEn and Email using real Contacts
        var contactLookup = await harness.LookupRegistry.ResolveByNaturalKeysBatchAsync(
            "crm.contact",
            ["Fahad Al-Dosari", "fahad@ittihad.sa"]
        );
        contactLookup.IsSuccess.Should().BeTrue();
        contactLookup.Value.Should().ContainKeys("Fahad Al-Dosari", "fahad@ittihad.sa");
        contactLookup
            .Value["Fahad Al-Dosari"]
            .Id.Should()
            .Be(contactLookup.Value["fahad@ittihad.sa"].Id);
    }

    [Fact]
    public async Task CrmEntityLookupProvider_ResolvesArabicAccountAndContactNamesAndPrioritizesExactEmail()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = new FullAccessTestCurrentUser(tenantId);
        using var crmDb = new PostgreSqlCRMDbContext(
            new DbContextOptionsBuilder<PostgreSqlCRMDbContext>()
                .UseInMemoryDatabase($"crm-ar-{Guid.NewGuid():N}")
                .Options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            currentUser
        );

        var accContactId = Guid.NewGuid();
        var contactContact1 = Guid.NewGuid();
        var contactContact2 = Guid.NewGuid();

        var account = new CRM.Domain.Entities.CrmAccountContactRef
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            CanonicalContactId = accContactId,
            ContactTypeSnapshot = CRM.Domain.Enums.ContactTypeSnapshot.Organization,
            CommercialTierCode = "Gold",
            IsActive = true,
            OwnerUserId = currentUser.Id!.Value,
            CreatedAt = DateTime.UtcNow,
        };
        var contact1 = new CRM.Domain.Entities.CrmPersonContactRef
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PersonContactId = contactContact1,
            IsActive = true,
            OwnerUserId = currentUser.Id!.Value,
            CreatedAt = DateTime.UtcNow.AddMinutes(-5),
        };
        var contact2 = new CRM.Domain.Entities.CrmPersonContactRef
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PersonContactId = contactContact2,
            IsActive = true,
            OwnerUserId = currentUser.Id!.Value,
            CreatedAt = DateTime.UtcNow,
        };
        crmDb.AccountContactRefs.Add(account);
        crmDb.PersonContactRefs.AddRange(contact1, contact2);
        await crmDb.SaveChangesAsync();

        var summariesMap = new Dictionary<Guid, CrmContactMaskedSummaryDto>
        {
            [accContactId] = new(
                accContactId,
                "Jeddah Sports Holdings",
                "شركة جدة القابضة",
                "Organization",
                true
            ),
            [contactContact1] = new(contactContact1, "Fahad Al-Dosari", "فهد الدوسري", "Person", true),
            [contactContact2] = new(contactContact2, "fahad@club.sa", "سارة علي", "Person", true),
        };
        var contactsMap = new Dictionary<Guid, IReadOnlyList<CrmContactPointDto>>
        {
            [contactContact1] =
            [
                new(Guid.NewGuid(), contactContact1, "Email", "fahad@club.sa", true, true),
            ],
            [contactContact2] =
            [
                new(Guid.NewGuid(), contactContact2, "Email", "sara@club.sa", true, true),
            ],
        };

        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        contactRead
            .GetContactSummaryAsync(accContactId, Arg.Any<CancellationToken>())
            .Returns(summariesMap[accContactId]);
        contactRead
            .GetContactSummaryAsync(contactContact1, Arg.Any<CancellationToken>())
            .Returns(summariesMap[contactContact1]);
        contactRead
            .GetContactPointsAsync(contactContact1, Arg.Any<CancellationToken>())
            .Returns(contactsMap[contactContact1]);
        // Deliberately give newer contact2 a LegalNameEn matching contact1's Email to confirm exact Email wins over name match
        contactRead
            .GetContactSummaryAsync(contactContact2, Arg.Any<CancellationToken>())
            .Returns(summariesMap[contactContact2]);
        contactRead
            .GetContactPointsAsync(contactContact2, Arg.Any<CancellationToken>())
            .Returns(contactsMap[contactContact2]);
        contactRead
            .GetContactSummariesBatchAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                var ids = ci.ArgAt<IReadOnlyCollection<Guid>>(0);
                IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto> res = ids.Where(
                        summariesMap.ContainsKey
                    )
                    .ToDictionary(id => id, id => summariesMap[id]);
                return Task.FromResult(res);
            });
        contactRead
            .GetContactPointsBatchAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                var ids = ci.ArgAt<IReadOnlyCollection<Guid>>(0);
                IReadOnlyDictionary<Guid, IReadOnlyList<CrmContactPointDto>> res =
                    ids.ToDictionary(
                        id => id,
                        id =>
                            contactsMap.TryGetValue(id, out var pts)
                                ? pts
                                : (IReadOnlyList<CrmContactPointDto>)[]
                    );
                return Task.FromResult(res);
            });

        var flsResolver = Substitute.For<IRestrictedFieldsResolver>();
        flsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var provider = new CrmEntityLookupProvider(
            crmDb,
            contactRead,
            flsResolver,
            currentUser,
            new CrmRecordVisibilityPolicy(crmDb)
        );
        var scope = EntityLookupScope.ForTenants([tenantId]);

        var accRes = await provider.ResolveByNaturalKeysBatchAsync(
            "crm.account",
            ["  شركة جدة القابضة  "],
            scope,
            CancellationToken.None
        );
        accRes.Should().ContainKey("شركة جدة القابضة");
        accRes["شركة جدة القابضة"].Item.Id.Should().Be(account.Id);

        var conRes = await provider.ResolveByNaturalKeysBatchAsync(
            "crm.contact",
            ["  فهد الدوسري ", "FAHAD@CLUB.SA", "سارة علي"],
            scope,
            CancellationToken.None
        );
        conRes["فهد الدوسري"].Item.Id.Should().Be(contact1.Id);
        // Exact Email on contact1 wins over newer contact2's LegalNameEn
        conRes["FAHAD@CLUB.SA"].Item.Id.Should().Be(contact1.Id);
        conRes["سارة علي"].Item.Id.Should().Be(contact2.Id);
    }

    [Fact]
    public async Task ExecuteImportAsync_SingleSheetCrmImport_SendsNotificationWithHumanReadableDisplayName()
    {
        var tenantId = Guid.NewGuid();
        var harness = BuildRealCrmHarness(tenantId);

        using var wb = new MemoryStream();
        using (var book = new XLWorkbook())
        {
            var ws = book.Worksheets.Add("Leads");
            ws.Cell(1, 1).Value = "ExternalKey";
            ws.Cell(1, 2).Value = "Title";
            ws.Cell(1, 3).Value = "Email";
            ws.Cell(1, 4).Value = "Status";
            ws.Cell(2, 1).Value = "LEAD-NOTIF-1";
            ws.Cell(2, 2).Value = "Notification Test Lead";
            ws.Cell(2, 3).Value = "notif@club.sa";
            ws.Cell(2, 4).Value = "New";
            book.SaveAs(wb);
        }
        wb.Position = 0;

        var inspect = await harness.Orchestrator.InspectUploadAsync(
            "crm.lead",
            wb,
            "leads.xlsx",
            multiSheet: false
        );
        inspect.IsSuccess.Should().BeTrue(inspect.Error?.Message);

        var mappings = inspect
            .Value.Sheets[0]
            .SuggestedMappings.Where(m =>
                !m.IsDiagnosticColumn && !string.IsNullOrWhiteSpace(m.TargetFieldKey)
            )
            .Select(m => new DataExchangeColumnMapping(m.SourceColumnHeader, m.TargetFieldKey!))
            .ToList();

        var execute = await harness.Orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                UploadId: inspect.Value.UploadId,
                Format: "xlsx",
                OriginalFileName: "leads.xlsx",
                EntityKey: "crm.lead",
                IsMultiSheet: false,
                Mode: DataExchangeImportMode.Upsert,
                OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: null,
                Mappings: mappings,
                SheetMappings: null
            )
        );

        execute.IsSuccess.Should().BeTrue(execute.Error?.Message);
        execute.Value.CommittedRows.Should().Be(1);

        await harness
            .NotificationService.Received(1)
            .SendAsync(
                title: "Data Exchange Completed: Commercial Leads",
                body: Arg.Is<string>(b =>
                    !string.IsNullOrEmpty(b) && b.Contains("Committed 1 row(s)")
                ),
                type: NotificationType.Success,
                target: NotificationTarget.User,
                userId: harness.CurrentUser.Id,
                tenantId: tenantId,
                category: NotificationCategory.System,
                actionUrl: "/data-exchange",
                metadataJson: Arg.Any<string?>(),
                ct: Arg.Any<CancellationToken>()
            );
    }

    private sealed record RealCrmTestHarness(
        DataExchangeOrchestrator Orchestrator,
        PostgreSqlDataTransferDbContext DataTransferDb,
        PostgreSqlCRMDbContext CrmDb,
        PostgreSqlContactsDbContext ContactDb,
        IEntityLookupRegistry LookupRegistry,
        INotificationService NotificationService,
        ICurrentUser CurrentUser
    );

    private static RealCrmTestHarness BuildRealCrmHarness(Guid tenantId)
    {
        var dbOpts = new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" };
        var currentUser = new FullAccessTestCurrentUser(tenantId);

        var dtDb = new PostgreSqlDataTransferDbContext(
            new DbContextOptionsBuilder<PostgreSqlDataTransferDbContext>()
                .UseInMemoryDatabase($"dt-{Guid.NewGuid():N}")
                .Options,
            dbOpts,
            currentUser
        );
        var crmDb = new PostgreSqlCRMDbContext(
            new DbContextOptionsBuilder<PostgreSqlCRMDbContext>()
                .UseInMemoryDatabase($"crm-{Guid.NewGuid():N}")
                .Options,
            dbOpts,
            currentUser
        );
        var contactDb = new PostgreSqlContactsDbContext(
            new DbContextOptionsBuilder<PostgreSqlContactsDbContext>()
                .UseInMemoryDatabase($"contact-{Guid.NewGuid():N}")
                .Options,
            dbOpts,
            currentUser
        );

        var contactRead = new CrmContactDirectoryReadService(contactDb, currentUser);
        var contactWrite = new CrmContactDirectoryWriteFacade(contactDb, currentUser);
        var pipelineRepo = new CrmPipelineRepository(crmDb);
        var visibilityPolicy = new CrmRecordVisibilityPolicy(crmDb);

        var flsResolver = Substitute.For<IRestrictedFieldsResolver>();
        flsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        IEntityDataExchangeProvider[] providers =
        [
            new CrmAccountDataExchangeProvider(
                crmDb,
                contactRead,
                contactWrite,
                currentUser,
                visibilityPolicy,
                flsResolver
            ),
            new CrmContactDataExchangeProvider(
                crmDb,
                contactRead,
                contactWrite,
                currentUser,
                visibilityPolicy,
                flsResolver
            ),
            new CrmLeadDataExchangeProvider(crmDb, currentUser, visibilityPolicy, flsResolver),
            new CrmOpportunityDataExchangeProvider(
                crmDb,
                pipelineRepo,
                contactRead,
                null,
                currentUser,
                visibilityPolicy,
                flsResolver
            ),
            new CrmActivityDataExchangeProvider(
                crmDb,
                contactRead,
                null,
                currentUser,
                visibilityPolicy,
                flsResolver
            ),
        ];

        var entityTypes = new EntityTypeRegistry();
        new CrmEntityTypeCatalog().Register(entityTypes);

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetEffectiveScopeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(DataScope.OwnTenant);
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<IReadOnlyList<Guid>?>(_ => new List<Guid> { tenantId });

        IEntityLookupProvider[] lookupProviders =
        [
            new CrmEntityLookupProvider(
                crmDb,
                contactRead,
                flsResolver,
                currentUser,
                visibilityPolicy
            ),
        ];
        var lookupRegistry = new EntityLookupRegistry(
            lookupProviders,
            entityTypes,
            currentUser,
            dataScope,
            NullLogger<EntityLookupRegistry>.Instance
        );

        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .GetLimitAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        var quotaCounter = Substitute.For<IQuotaCounterService>();
        quotaCounter
            .GetQuotaStatusAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new QuotaStatusSnapshot(false, 0, 0, -1, -1));
        quotaCounter
            .TryReserveSlotsAsync(
                tenantId,
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci => new QuotaReservationLeaseResult(
                true,
                Guid.NewGuid(),
                ci.ArgAt<int>(2),
                1000,
                -1,
                null
            ));

        var notificationService = Substitute.For<INotificationService>();
        var orchestrator = new DataExchangeOrchestrator(
            dtDb,
            providers,
            new SpreadsheetStreamEngine(),
            new InMemoryBlobStorage(),
            currentUser,
            featureChecker,
            quotaCounter,
            flsResolver,
            new NoOpCustomFieldBatchDataExchangeBridge(),
            entityTypes,
            lookupRegistry,
            Substitute.For<IAuditService>(),
            NullLogger<DataExchangeOrchestrator>.Instance,
            notificationService
        );

        return new RealCrmTestHarness(
            orchestrator,
            dtDb,
            crmDb,
            contactDb,
            lookupRegistry,
            notificationService,
            currentUser
        );
    }

    private static List<DataExchangeSheetMappingInputDto> BuildMappingsInSheetOrder(
        IReadOnlyList<DataExchangeInspectedSheetDto> inspectedSheets,
        IEnumerable<string> orderedSheetNames,
        DataExchangeImportMode mode
    )
    {
        var byName = inspectedSheets.ToDictionary(
            s => s.SheetName,
            StringComparer.OrdinalIgnoreCase
        );
        var list = new List<DataExchangeSheetMappingInputDto>();
        foreach (var sheetName in orderedSheetNames)
        {
            var sheet = byName[sheetName];
            var cols = sheet
                .SuggestedMappings.Where(m =>
                    !m.IsDiagnosticColumn && !string.IsNullOrWhiteSpace(m.TargetFieldKey)
                )
                .Select(m => new DataExchangeColumnMapping(m.SourceColumnHeader, m.TargetFieldKey!))
                .ToList();
            list.Add(
                new DataExchangeSheetMappingInputDto(
                    sheet.SheetName,
                    sheet.SuggestedEntityKey!,
                    mode,
                    cols
                )
            );
        }

        return list;
    }

    private static MemoryStream BuildFiveSheetReverseOrderWorkbook()
    {
        var ms = new MemoryStream();
        using var wb = new XLWorkbook();

        // Sheet 1: Activities (deepest child placed first on purpose)
        var activities = wb.Worksheets.Add("Activities");
        WriteRows(
            activities,
            ["ExternalKey", "ActivityKind", "Summary", "Account", "Lead", "Opportunity"],
            [
                [
                    "ACT-1",
                    "CallLog",
                    "Intro Call With Committee",
                    "al-nassr sports holding",
                    "  academy expansion lead  ",
                    "pitch floodlights deal",
                ],
                [
                    "ACT-2",
                    "MeetingLog",
                    "Stadium Walkthrough Notes",
                    "نادي الهلال الرياضي",
                    "lead-valid-1",
                    "VIP Box Renewal",
                ],
                ["ACT-3", "Note", "Blocked On Bad Account", "Bad Account Co", "LEAD-VALID-1", ""],
                [
                    "ACT-4",
                    "Note",
                    "Blocked On Bad Lead Title",
                    "",
                    "Broken Lead Without Valid Email",
                    "",
                ],
            ]
        );

        // Sheet 2: Opportunities
        var opps = wb.Worksheets.Add("Opportunities");
        WriteRows(
            opps,
            ["ExternalKey", "Title", "Account", "Lead", "DealKind", "EstimatedAmount"],
            [
                [
                    "OPP-1",
                    "Pitch Floodlights Deal",
                    "ACC-1",
                    "  academy expansion lead  ",
                    "NewBusiness",
                    "150000",
                ],
                [
                    "OPP-2",
                    "VIP Box Renewal",
                    "نادي الهلال الرياضي",
                    "TARIQ@HILAL.SA",
                    "Renewal",
                    "90000",
                ],
                ["OPP-3", "Blocked Email Opp", "", "bad-email-address", "Expansion", "50000"],
            ]
        );

        // Sheet 3: Leads
        var leads = wb.Worksheets.Add("Leads");
        WriteRows(
            leads,
            ["ExternalKey", "Title", "Email", "CompanyName", "Status"],
            [
                [
                    "LEAD-VALID-1",
                    "Academy Expansion Lead",
                    "tariq@hilal.sa",
                    "Al-Hilal Club",
                    "New",
                ],
                [
                    "LEAD-BAD-1",
                    "Broken Lead Without Valid Email",
                    "bad-email-address",
                    "Broken Co",
                    "New",
                ],
            ]
        );

        // Sheet 4: Contacts
        var contacts = wb.Worksheets.Add("Contacts");
        WriteRows(
            contacts,
            ["ExternalKey", "FullNameEn", "FullNameAr", "Email", "PrimaryAccount", "IsActive"],
            [
                [
                    "CON-1",
                    "Layla Al-Mansour",
                    "ليلى المنصور",
                    "layla@nassr.sa",
                    "Al-Nassr Sports Holding",
                    "true",
                ],
                ["CON-2", "Omar Al-Harbi", "عمر الحربي", "omar@hilal.sa", "ACC-2", "نعم"],
                ["CON-3", "Blocked Contact", "جهة محجوبة", "blocked@bad.sa", "ACC-BAD", "true"],
            ]
        );

        // Sheet 5: Accounts (root parent placed last on purpose)
        var accounts = wb.Worksheets.Add("Accounts");
        WriteRows(
            accounts,
            [
                "ExternalKey",
                "OrganizationNameEn",
                "OrganizationNameAr",
                "Email",
                "CommercialTierCode",
                "IsActive",
            ],
            [
                [
                    "ACC-1",
                    "Al-Nassr Sports Holding",
                    "شركة النصر الرياضية",
                    "commercial@nassr.sa",
                    "Gold",
                    "true",
                ],
                [
                    "ACC-2",
                    "Al-Hilal Sports Co",
                    "نادي الهلال الرياضي",
                    "info@hilal.sa",
                    "Platinum",
                    "true",
                ],
                [
                    "ACC-BAD",
                    "Bad Account Co",
                    "حساب غير صالح",
                    "not-a-valid-email",
                    "Standard",
                    "true",
                ],
            ]
        );

        wb.SaveAs(ms);
        ms.Position = 0;
        return ms;
    }

    private static MemoryStream BuildFollowUpSeedWorkbook()
    {
        var ms = new MemoryStream();
        using var wb = new XLWorkbook();
        WriteRows(
            wb.Worksheets.Add("Accounts"),
            [
                "ExternalKey",
                "OrganizationNameEn",
                "OrganizationNameAr",
                "Email",
                "CommercialTierCode",
                "IsActive",
            ],
            [
                [
                    "SEED-ACC-1",
                    "Al-Ittihad Club",
                    "نادي الاتحاد",
                    "corp@ittihad.sa",
                    "Enterprise",
                    "true",
                ],
            ]
        );
        WriteRows(
            wb.Worksheets.Add("Contacts"),
            ["ExternalKey", "FullNameEn", "FullNameAr", "Email", "PrimaryAccount", "IsActive"],
            [
                [
                    "SEED-CON-1",
                    "Fahad Al-Dosari",
                    "فهد الدوسري",
                    "fahad@ittihad.sa",
                    "SEED-ACC-1",
                    "true",
                ],
            ]
        );
        WriteRows(
            wb.Worksheets.Add("Leads"),
            ["ExternalKey", "Title", "Email", "Status"],
            [
                ["SEED-LEAD-1", "Stadium LED Sponsorship", "sponsor@club.sa", "New"],
            ]
        );
        wb.SaveAs(ms);
        ms.Position = 0;
        return ms;
    }

    private static MemoryStream BuildFollowUpChildWorkbook()
    {
        var ms = new MemoryStream();
        using var wb = new XLWorkbook();
        WriteRows(
            wb.Worksheets.Add("Opportunities"),
            ["ExternalKey", "Title", "Account", "Lead", "DealKind", "EstimatedAmount"],
            [
                [
                    "FOLLOW-OPP-1",
                    "Follow-Up LED Deal",
                    "seed-acc-1",
                    "  stadium led sponsorship  ",
                    "NewBusiness",
                    "200000",
                ],
            ]
        );
        WriteRows(
            wb.Worksheets.Add("Activities"),
            ["ExternalKey", "ActivityKind", "Summary", "Account", "Lead", "Opportunity"],
            [
                [
                    "FOLLOW-ACT-1",
                    "MeetingLog",
                    "Follow-Up Deal Kickoff",
                    "  al-ittihad club  ",
                    "Stadium LED Sponsorship",
                    "Follow-Up LED Deal",
                ],
            ]
        );
        wb.SaveAs(ms);
        ms.Position = 0;
        return ms;
    }

    private static void WriteRows(
        IXLWorksheet sheet,
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<string>> rows
    )
    {
        for (var c = 0; c < headers.Count; c++)
            sheet.Cell(1, c + 1).Value = headers[c];

        for (var r = 0; r < rows.Count; r++)
        {
            for (var c = 0; c < rows[r].Count; c++)
                sheet.Cell(r + 2, c + 1).Value = rows[r][c];
        }
    }

    private static void AssertSheetContainsDiagnostic(
        IXLWorksheet sheet,
        string expectedErrorCode,
        string expectedCascadeRef
    )
    {
        var lastCol = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;
        lastCol.Should().BeGreaterThan(0);
        lastRow.Should().BeGreaterThan(1);

        var headers = Enumerable
            .Range(1, lastCol)
            .ToDictionary(
                c => sheet.Cell(1, c).GetString(),
                c => c,
                StringComparer.OrdinalIgnoreCase
            );
        headers.Should().ContainKeys("_ErrorCode", "_CascadeParentRef");

        var errCol = headers["_ErrorCode"];
        var cascadeCol = headers["_CascadeParentRef"];
        var matched = Enumerable
            .Range(2, lastRow - 1)
            .Any(r =>
                string.Equals(
                    sheet.Cell(r, errCol).GetString(),
                    expectedErrorCode,
                    StringComparison.OrdinalIgnoreCase
                )
                && string.Equals(
                    sheet.Cell(r, cascadeCol).GetString(),
                    expectedCascadeRef,
                    StringComparison.OrdinalIgnoreCase
                )
            );
        matched
            .Should()
            .BeTrue(
                $"expected row with _ErrorCode='{expectedErrorCode}' and _CascadeParentRef='{expectedCascadeRef}' in sheet '{sheet.Name}'"
            );
    }

    private sealed class FullAccessTestCurrentUser(Guid tenantId) : ICurrentUser
    {
        public Guid? Id { get; } = Guid.NewGuid();
        public string? Username => "crm-e2e-tester";
        public bool IsAuthenticated => true;
        public bool IsOperationalUser => true;
        public bool IsSuperUser => false;
        public bool IsSystemProtectedUser => false;
        public Guid? TenantId => tenantId;
        public Guid? ClaimTenantId => tenantId;
        public string? TenantHierarchyPath => null;
        public bool IncludeChildTenants => false;
        public Guid? ContextTenantId => null;
        public Guid? EffectiveTenantId => tenantId;
        public IEnumerable<string> Roles => ["User"];
        public IEnumerable<string> Permissions => [];
        public IReadOnlyDictionary<string, List<string>> RestrictedFields { get; } =
            new Dictionary<string, List<string>>();
        public IReadOnlyDictionary<string, string> PermissionScopes { get; } =
            new Dictionary<string, string>();
        public string? IpAddress => "127.0.0.1";
        public string? UserAgent => "UnitTest";

        public bool HasPermission(string permission) => true;

        public bool HasPermissionForTenant(string permission, Guid? targetTenantId) =>
            targetTenantId == tenantId;

        public bool CanAccessTenant(Guid? targetTenantId) => targetTenantId == tenantId;

        public bool HasRole(string role) =>
            role.Equals("User", StringComparison.OrdinalIgnoreCase);

        public string? GetClaim(string claimType) => null;
    }

    private sealed class InMemoryBlobStorage : IBlobStorage
    {
        private readonly Dictionary<(string Container, string FileName), byte[]> _store = new();

        public async Task<string> UploadAsync(
            string container,
            string fileName,
            Stream data,
            string? contentType = null,
            CancellationToken ct = default
        )
        {
            using var ms = new MemoryStream();
            await data.CopyToAsync(ms, ct);
            _store[(container, fileName)] = ms.ToArray();
            return $"{container}/{fileName}";
        }

        public Task<Stream?> DownloadAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        ) =>
            _store.TryGetValue((container, fileName), out var bytes)
                ? Task.FromResult<Stream?>(new MemoryStream(bytes, writable: false))
                : Task.FromResult<Stream?>(null);

        public Task<bool> DeleteAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        ) => Task.FromResult(_store.Remove((container, fileName)));

        public Task<string> GetUrlAsync(
            string container,
            string fileName,
            TimeSpan? expiry = null,
            CancellationToken ct = default
        ) => Task.FromResult($"memory://{container}/{fileName}");

        public Task<bool> ExistsAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        ) => Task.FromResult(_store.ContainsKey((container, fileName)));
    }
}
