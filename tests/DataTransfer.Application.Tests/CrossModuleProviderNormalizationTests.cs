using ClosedXML.Excel;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.DataExchange;
using Contacts.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.DataExchange;
using CRM.Infrastructure.Persistence;
using CRM.Infrastructure.Services;
using DataTransfer.Application.DTOs;
using DataTransfer.Domain.Enums;
using DataTransfer.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.DataExchange;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace DataTransfer.Application.Tests;

public sealed class CrossModuleProviderNormalizationTests
{
    [Fact]
    public async Task CrmLead_NormalizesMoneyEmailPhoneNullPlaceholdersAndPreservesDecision()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = new TestCurrentUser(tenantId);
        using var crmDb = CreateCrmDb(tenantId, currentUser);
        var provider = new CrmLeadDataExchangeProvider(
            crmDb,
            currentUser,
            new CrmRecordVisibilityPolicy(crmDb),
            CreateEmptyFls()
        );

        var row = new DataExchangeRowPayload(
            SheetName: "Leads",
            RowNumber: 2,
            ExternalKey: null,
            Values: new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Title"] = "Annual Pitch Deal",
                ["CompanyName"] = "Al-Nile Academy",
                ["ContactName"] = "Omar Hassan",
                ["Email"] = "mailto:Lead.One@Club.Test",
                ["Phone"] = "٠٠٢٠ ١٠٠-١٢٣-٤٥٦٧",
                ["EstimatedValue"] = "USD 1,250.50",
                ["Currency"] = "usd",
                ["Status"] = "qualified",
                ["QualificationDecision"] = "Qualified",
                ["Source"] = "Website",
            },
            ResolvedLookups: new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
        );

        var ctx = CreateContext(
            tenantId,
            DataExchangeImportMode.Upsert,
            [
                "Title",
                "CompanyName",
                "ContactName",
                "Email",
                "Phone",
                "EstimatedValue",
                "Currency",
                "Status",
                "QualificationDecision",
                "Source",
            ],
            actorUserId: currentUser.Id
        );

        var validationErrors = await provider.ValidateRowAsync(row, ctx);
        validationErrors.Should().BeEmpty();

        var insertResult = await provider.ExecuteChunkAsync([row], ctx);
        insertResult.Outcomes.Count(o => o.Success && o.WasCreated).Should().Be(1);
        insertResult.Outcomes.Single().Success.Should().BeTrue();

        var saved = await crmDb.Set<CrmLead>().SingleAsync();
        saved.Email.Should().Be("lead.one@club.test");
        saved.Phone.Should().Be("+201001234567");
        saved.EstimatedValue.Should().Be(1250.50m);
        saved.Currency.Should().Be("USD");
        saved.Status.Should().Be(LeadStatus.Qualified);
        saved.QualificationDecision.Should().Be(QualificationDecision.Qualified);

        // Update with N/A QualificationDecision should NOT clear existing decision,
        // and display-name wrapped Email must match existing normalized lead.
        var updateRow = new DataExchangeRowPayload(
            SheetName: "Leads",
            RowNumber: 3,
            ExternalKey: null,
            Values: new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Title"] = "Annual Pitch Deal Updated",
                ["Email"] = "Omar Hassan <Lead.One@Club.Test>",
                ["QualificationDecision"] = "N/A",
            },
            ResolvedLookups: new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
        );

        var updateCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Upsert,
            ["Title", "Email", "QualificationDecision"],
            actorUserId: currentUser.Id
        );

        var updateResult = await provider.ExecuteChunkAsync([updateRow], updateCtx);
        updateResult.Outcomes.Count(o => o.Success && !o.WasCreated).Should().Be(1);

        var updated = await crmDb.Set<CrmLead>().SingleAsync();
        updated.Title.Should().Be("Annual Pitch Deal Updated");
        updated.QualificationDecision.Should().Be(QualificationDecision.Qualified);

        // Reject Converted status, long Currency, bad email, scientific phone
        var badRow = new DataExchangeRowPayload(
            SheetName: "Leads",
            RowNumber: 4,
            ExternalKey: null,
            Values: new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Title"] = "Bad Lead",
                ["Email"] = "not-an-email",
                ["Phone"] = "2.01E+11",
                ["Currency"] = "EURO",
                ["Status"] = "Converted",
            },
            ResolvedLookups: new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
        );

        var badErrors = await provider.ValidateRowAsync(badRow, ctx);
        badErrors.Should().Contain(e => e.ColumnKey == "Email");
        badErrors
            .Should()
            .Contain(e =>
                e.ColumnKey == "Phone" && e.ErrorCode == "SCIENTIFIC_NOTATION_CORRUPTION"
            );
        badErrors
            .Should()
            .Contain(e => e.ColumnKey == "Currency" && e.ErrorCode == "MAX_LENGTH_EXCEEDED");
        badErrors.Should().Contain(e => e.ColumnKey == "Status");
    }

    [Fact]
    public async Task CrmAccount_And_CrmContact_ValidateNormalizeAndPreserveNullPlaceholders()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = new TestCurrentUser(tenantId);
        using var crmDb = CreateCrmDb(tenantId, currentUser);

        var orgContactId = Guid.NewGuid();
        var personContactId = Guid.NewGuid();
        IReadOnlyList<BatchContactEnsureRequestItem>? capturedOrgBatch = null;
        IReadOnlyList<BatchContactEnsureRequestItem>? capturedPersonBatch = null;

        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();
        contactRead
            .FindCandidateContactsAsync(
                Arg.Any<string>(),
                Arg.Any<CrmContactDirectoryReadPurpose>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([]);
        contactRead
            .ResolveContactIdsBatchAsync(
                Arg.Any<string>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                var kind = ci.ArgAt<string>(0);
                var names = ci.ArgAt<IReadOnlyCollection<string>>(1);
                var emails = ci.ArgAt<IReadOnlyCollection<string>>(2);
                var byName = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
                var byEmail = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);

                if (
                    string.Equals(kind, "Organization", StringComparison.OrdinalIgnoreCase)
                    && capturedOrgBatch is not null
                )
                {
                    if (names.Contains("Pyramids Sports Co", StringComparer.OrdinalIgnoreCase))
                        byName["Pyramids Sports Co"] = orgContactId;
                    if (emails.Contains("sales@pyramids.test", StringComparer.OrdinalIgnoreCase))
                        byEmail["sales@pyramids.test"] = orgContactId;
                }
                else if (
                    string.Equals(kind, "Person", StringComparison.OrdinalIgnoreCase)
                    && capturedPersonBatch is not null
                )
                {
                    if (names.Contains("Hossam Adel", StringComparer.OrdinalIgnoreCase))
                        byName["Hossam Adel"] = personContactId;
                    if (emails.Contains("hossam@pyramids.test", StringComparer.OrdinalIgnoreCase))
                        byEmail["hossam@pyramids.test"] = personContactId;
                }

                return Task.FromResult<CrmContactBatchMatchResult?>(
                    new CrmContactBatchMatchResult(byName, byEmail)
                );
            });

        var contactWrite = Substitute.For<ICrmContactDirectoryWriteFacade>();
        contactWrite
            .EnsureContactsBatchAsync(
                Arg.Any<IReadOnlyList<BatchContactEnsureRequestItem>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
            {
                var items = ci.ArgAt<IReadOnlyList<BatchContactEnsureRequestItem>>(0);
                if (items.Any(i => i.Kind == "Organization"))
                {
                    capturedOrgBatch = items;
                    return Task.FromResult<IReadOnlyDictionary<int, BatchContactEnsureResultItem>>(
                        items.ToDictionary(
                            i => i.RowNumber,
                            i => new BatchContactEnsureResultItem(i.RowNumber, orgContactId, true)
                        )
                    );
                }

                capturedPersonBatch = items;
                return Task.FromResult<IReadOnlyDictionary<int, BatchContactEnsureResultItem>>(
                    items.ToDictionary(
                        i => i.RowNumber,
                        i => new BatchContactEnsureResultItem(i.RowNumber, personContactId, true)
                    )
                );
            });

        var visibilityPolicy = new CrmRecordVisibilityPolicy(crmDb);
        var emptyFls = CreateEmptyFls();
        var accountProvider = new CrmAccountDataExchangeProvider(
            crmDb,
            contactRead,
            contactWrite,
            currentUser,
            visibilityPolicy,
            emptyFls
        );
        var accountCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Upsert,
            ["OrganizationNameEn", "Email", "Phone", "CommercialTierCode", "PreferredCurrencyCode"],
            actorUserId: currentUser.Id
        );

        var invalidAccountRow = new DataExchangeRowPayload(
            "Accounts",
            2,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["OrganizationNameEn"] = "Bad Corp",
                ["Email"] = "invalid-email",
                ["Phone"] = "123",
                ["CommercialTierCode"] = "Diamond",
                ["PreferredCurrencyCode"] = "EURO",
            },
            new()
        );

        var accValidation = await accountProvider.ValidateRowAsync(invalidAccountRow, accountCtx);
        accValidation.Should().Contain(e => e.ColumnKey == "Email");
        accValidation
            .Should()
            .Contain(e => e.ColumnKey == "Phone" && e.ErrorCode == "INVALID_PHONE");
        accValidation.Should().Contain(e => e.ColumnKey == "CommercialTierCode");
        accValidation
            .Should()
            .Contain(e =>
                e.ColumnKey == "PreferredCurrencyCode" && e.ErrorCode == "MAX_LENGTH_EXCEEDED"
            );

        // Ensure invalid row fails without invoking ICrmContactDirectoryWriteFacade
        var invalidExec = await accountProvider.ExecuteChunkAsync([invalidAccountRow], accountCtx);
        invalidExec.Outcomes.Single().Success.Should().BeFalse();
        capturedOrgBatch.Should().BeNull();

        var validAccountRow = new DataExchangeRowPayload(
            "Accounts",
            3,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["OrganizationNameEn"] = "Pyramids Sports Co",
                ["Email"] = "Sales <Sales@Pyramids.Test>",
                ["Phone"] = "+20 (100) 999-8877",
                ["CommercialTierCode"] = "gold",
                ["PreferredCurrencyCode"] = "egp",
            },
            new()
        );

        var validExec = await accountProvider.ExecuteChunkAsync([validAccountRow], accountCtx);
        validExec.Outcomes.Count(o => o.Success && o.WasCreated).Should().Be(1);
        capturedOrgBatch.Should().NotBeNull();
        capturedOrgBatch![0].PrimaryEmail.Should().Be("sales@pyramids.test");
        capturedOrgBatch[0].PrimaryPhone.Should().Be("+201009998877");

        var savedAccount = await crmDb.Set<CrmAccountContactRef>().SingleAsync();
        savedAccount.CommercialTierCode.Should().Be("Gold");
        savedAccount.PreferredCurrencyCode.Should().Be("EGP");

        // Update Account with N/A CommercialTierCode keeps Gold intact
        var accountUpdateRow = new DataExchangeRowPayload(
            "Accounts",
            4,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["OrganizationNameEn"] = "Pyramids Sports Co",
                ["CommercialTierCode"] = "N/A",
                ["PreferredCurrencyCode"] = "-",
            },
            new()
        );
        var accountUpdateCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Update,
            ["OrganizationNameEn", "CommercialTierCode", "PreferredCurrencyCode"],
            actorUserId: currentUser.Id
        );
        var accountUpdRes = await accountProvider.ExecuteChunkAsync(
            [accountUpdateRow],
            accountUpdateCtx
        );
        accountUpdRes.Outcomes.Count(o => o.Success && !o.WasCreated).Should().Be(1);
        savedAccount.CommercialTierCode.Should().Be("Gold");
        savedAccount.PreferredCurrencyCode.Should().Be("EGP");

        // Contact test: valid insert passes normalized values; N/A PrimaryAccount preserves FK
        var contactProvider = new CrmContactDataExchangeProvider(
            crmDb,
            contactRead,
            contactWrite,
            currentUser,
            visibilityPolicy,
            emptyFls
        );
        var contactCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Upsert,
            ["FullNameEn", "Email", "Phone", "PrimaryAccount"],
            actorUserId: currentUser.Id
        );

        var validContactRow = new DataExchangeRowPayload(
            "Contacts",
            2,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["FullNameEn"] = "Hossam Adel",
                ["Email"] = "mailto:Hossam@Pyramids.Test",
                ["Phone"] = "٠١٠٥٥٥٦٦٦٧٧",
                ["PrimaryAccount"] = savedAccount.Id.ToString(),
            },
            new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
            {
                ["PrimaryAccount"] = savedAccount.Id,
            }
        );

        var contactExec = await contactProvider.ExecuteChunkAsync([validContactRow], contactCtx);
        contactExec.Outcomes.Count(o => o.Success && o.WasCreated).Should().Be(1);
        capturedPersonBatch.Should().NotBeNull();
        capturedPersonBatch![0].PrimaryEmail.Should().Be("hossam@pyramids.test");
        capturedPersonBatch[0].PrimaryPhone.Should().Be("01055566677");

        var savedContact = await crmDb.Set<CrmPersonContactRef>().SingleAsync();
        savedContact.PrimaryAccountId.Should().Be(savedAccount.Id);

        var contactUpdateRow = new DataExchangeRowPayload(
            "Contacts",
            3,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["FullNameEn"] = "Hossam Adel",
                ["Email"] = "mailto:Hossam@Pyramids.Test",
                ["PrimaryAccount"] = "N/A",
            },
            new()
        );
        var contactUpdateCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Update,
            ["FullNameEn", "Email", "PrimaryAccount"],
            actorUserId: currentUser.Id
        );
        var contactUpdateRes = await contactProvider.ExecuteChunkAsync(
            [contactUpdateRow],
            contactUpdateCtx
        );
        contactUpdateRes.Outcomes.Count(o => o.Success && !o.WasCreated).Should().Be(1);
        savedContact.PrimaryAccountId.Should().Be(savedAccount.Id);
    }

    [Fact]
    public async Task CrmOpportunity_And_CrmActivity_NormalizeAndRejectInvalidInputs()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = new TestCurrentUser(tenantId);
        using var crmDb = CreateCrmDb(tenantId, currentUser);

        var stage = new CrmPipelineStage
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            StageKey = "default.discovery",
            SortOrder = 1,
            LabelEn = "Discovery",
            ProbabilityPercent = 10,
        };
        var pipeline = new CrmPipeline
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Key = "default",
            NameEn = "Default Sales Pipeline",
            IsDefault = true,
            EntityType = "deal",
            Stages = [stage],
        };
        stage.PipelineId = pipeline.Id;
        crmDb.Set<CrmPipeline>().Add(pipeline);
        await crmDb.SaveChangesAsync();

        var pipelineRepo = Substitute.For<ICrmPipelineRepository>();
        pipelineRepo.GetDefaultPipelineAsync(Arg.Any<CancellationToken>()).Returns(pipeline);
        pipelineRepo.EnsureDefaultPipelineAsync(Arg.Any<CancellationToken>()).Returns(pipeline);
        var contactRead = Substitute.For<ICrmContactDirectoryReadService>();

        var visibilityPolicy = new CrmRecordVisibilityPolicy(crmDb);
        var emptyFls = CreateEmptyFls();
        var oppProvider = new CrmOpportunityDataExchangeProvider(
            crmDb,
            pipelineRepo,
            contactRead,
            null,
            currentUser,
            visibilityPolicy,
            emptyFls
        );
        var oppCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Insert,
            ["Title", "DealKind", "EstimatedAmount", "CurrencyCode", "ExpectedCloseDate"],
            actorUserId: currentUser.Id
        );

        var goodOpp = new DataExchangeRowPayload(
            "Opps",
            2,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Title"] = "Club Software License",
                ["DealKind"] = "new business",
                ["EstimatedAmount"] = "١,٥٠٠.٢٥",
                ["CurrencyCode"] = "egp",
                ["ExpectedCloseDate"] = "15/03/2026",
            },
            new()
        );
        var badOpp = new DataExchangeRowPayload(
            "Opps",
            3,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Title"] = "Bad Currency Deal",
                ["CurrencyCode"] = "EURO",
            },
            new()
        );

        (await oppProvider.ValidateRowAsync(goodOpp, oppCtx)).Should().BeEmpty();
        (await oppProvider.ValidateRowAsync(badOpp, oppCtx))
            .Should()
            .Contain(e => e.ColumnKey == "CurrencyCode" && e.ErrorCode == "MAX_LENGTH_EXCEEDED");

        var oppResult = await oppProvider.ExecuteChunkAsync([goodOpp, badOpp], oppCtx);
        oppResult.Outcomes.Count(o => o.Success && o.WasCreated).Should().Be(1);
        oppResult.Outcomes.Count(o => !o.Success).Should().Be(1);

        var savedOpp = await crmDb.Set<CrmOpportunity>().SingleAsync();
        savedOpp.DealKind.Should().Be(DealKind.NewBusiness);
        savedOpp.EstimatedAmount.Should().Be(1500.25m);
        savedOpp.CurrencyCode.Should().Be("EGP");
        savedOpp.TargetCloseDate.Should().Be(new DateTime(2026, 3, 15, 0, 0, 0, DateTimeKind.Utc));

        // CrmActivity: token-normalized ActivityKind, Arabic bool ContainsPii, reject invalid date/bool
        var activityProvider = new CrmActivityDataExchangeProvider(
            crmDb,
            contactRead,
            null,
            currentUser,
            visibilityPolicy,
            emptyFls
        );
        var activityCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Insert,
            ["Opportunity", "ActivityKind", "Summary", "OccurredAtUtc", "ContainsPii"],
            actorUserId: currentUser.Id
        );

        var parentOppLookup = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
        {
            ["Opportunity"] = savedOpp.Id,
        };

        var goodAct = new DataExchangeRowPayload(
            "Activities",
            2,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Opportunity"] = savedOpp.Title,
                ["ActivityKind"] = "call log",
                ["Summary"] = "Introductory call",
                ["OccurredAtUtc"] = "15/03/2026 10:30",
                ["ContainsPii"] = "نعم",
            },
            parentOppLookup
        );
        var badDateAct = new DataExchangeRowPayload(
            "Activities",
            3,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Opportunity"] = savedOpp.Title,
                ["ActivityKind"] = "Note",
                ["Summary"] = "Bad date",
                ["OccurredAtUtc"] = "not-a-date",
                ["ContainsPii"] = "false",
            },
            parentOppLookup
        );
        var badBoolAct = new DataExchangeRowPayload(
            "Activities",
            4,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Opportunity"] = savedOpp.Title,
                ["ActivityKind"] = "Note",
                ["Summary"] = "Bad bool",
                ["OccurredAtUtc"] = "2026-03-15",
                ["ContainsPii"] = "maybe",
            },
            parentOppLookup
        );

        (await activityProvider.ValidateRowAsync(goodAct, activityCtx)).Should().BeEmpty();
        (await activityProvider.ValidateRowAsync(badDateAct, activityCtx))
            .Should()
            .Contain(e => e.ColumnKey == "OccurredAtUtc" && e.ErrorCode == "INVALID_DATETIME");
        (await activityProvider.ValidateRowAsync(badBoolAct, activityCtx))
            .Should()
            .Contain(e => e.ColumnKey == "ContainsPii" && e.ErrorCode == "INVALID_BOOLEAN");

        var actExec = await activityProvider.ExecuteChunkAsync(
            [goodAct, badDateAct, badBoolAct],
            activityCtx
        );
        actExec.Outcomes.Count(o => o.Success && o.WasCreated).Should().Be(1);
        actExec.Outcomes.Count(o => !o.Success).Should().Be(2);
        actExec.Outcomes.Single(o => o.RowNumber == 3).ErrorCode.Should().Be("INVALID_DATETIME");
        actExec.Outcomes.Single(o => o.RowNumber == 4).ErrorCode.Should().Be("INVALID_BOOLEAN");

        var savedAct = await crmDb.Set<CrmSalesActivity>().SingleAsync();
        savedAct.OpportunityId.Should().Be(savedOpp.Id);
        savedAct.ActivityKind.Should().Be(SalesActivityKind.CallLog);
        savedAct.ContainsPii.Should().BeTrue();
    }

    [Fact]
    public async Task Contacts_PersonOrgAndContactPoint_NormalizeAndDemoteConflictingPrimaries()
    {
        var tenantId = Guid.NewGuid();
        using var contactDb = CreateContactDb(tenantId);

        var personProvider = new PersonProfileDataExchangeProvider(contactDb);
        var personCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Insert,
            ["FullName", "DateOfBirth", "IsMinor", "Email", "Phone"]
        );

        // Excel OADate 38426 = 2005-03-15
        var goodPerson = new DataExchangeRowPayload(
            "People",
            2,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["FullName"] = "Youssef Tarek",
                ["DateOfBirth"] = "38426",
                ["IsMinor"] = "نعم",
                ["Email"] = "mailto:Youssef@Club.Test",
                ["Phone"] = "٠١٠١٢٣٤٥٦٧٨",
            },
            new()
        );
        var badPerson = new DataExchangeRowPayload(
            "People",
            3,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["FullName"] = "Broken Dates",
                ["DateOfBirth"] = "not-a-date",
                ["IsMinor"] = "not-a-bool",
            },
            new()
        );

        var badPersonValidation = await personProvider.ValidateRowAsync(badPerson, personCtx);
        badPersonValidation
            .Should()
            .Contain(e => e.ColumnKey == "DateOfBirth" && e.ErrorCode == "INVALID_DATE");
        badPersonValidation
            .Should()
            .Contain(e => e.ColumnKey == "IsMinor" && e.ErrorCode == "INVALID_BOOLEAN");

        var personExec = await personProvider.ExecuteChunkAsync([goodPerson, badPerson], personCtx);
        personExec.Outcomes.Count(o => o.Success && o.WasCreated).Should().Be(1);
        personExec.Outcomes.Count(o => !o.Success).Should().Be(1);

        var savedPerson = await contactDb.Set<PersonProfile>().SingleAsync();
        savedPerson.DateOfBirth.Should().Be(new DateTime(2005, 3, 15, 0, 0, 0, DateTimeKind.Utc));
        savedPerson.IsMinor.Should().BeTrue();

        var personContacts = await contactDb
            .Set<ContactPoint>()
            .Where(c => c.ContactId == savedPerson.ContactId)
            .ToListAsync();
        personContacts
            .Should()
            .Contain(c => c.Type == ContactPointType.Email && c.Value == "youssef@club.test");
        personContacts
            .Should()
            .Contain(c => c.Type == ContactPointType.Phone && c.Value == "01012345678");

        // ContactOrganization
        var orgProvider = new OrganizationProfileDataExchangeProvider(contactDb);
        var orgCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Insert,
            ["LegalName", "Email", "Phone"]
        );
        var goodOrg = new DataExchangeRowPayload(
            "Orgs",
            2,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["LegalName"] = "Ahly Holdings",
                ["Email"] = "Contact <Info@Ahly.Test>",
                ["Phone"] = "+966 (50) 111-2233",
            },
            new()
        );
        var orgExec = await orgProvider.ExecuteChunkAsync([goodOrg], orgCtx);
        orgExec.Outcomes.Count(o => o.Success && o.WasCreated).Should().Be(1);

        var orgContacts = await contactDb
            .Set<ContactPoint>()
            .Where(c => c.ContactId != savedPerson.ContactId)
            .ToListAsync();
        orgContacts
            .Should()
            .Contain(c => c.Type == ContactPointType.Email && c.Value == "info@ahly.test");
        orgContacts
            .Should()
            .Contain(c => c.Type == ContactPointType.Phone && c.Value == "+966501112233");

        // ContactContactPoint: adding a new primary Email contact demotes the existing primary Email on the same ContactId
        var cpProvider = new ContactPointDataExchangeProvider(contactDb);
        var cpCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Upsert,
            ["ContactRef", "Type", "Value", "IsPrimary"]
        );

        var newPrimaryRow = new DataExchangeRowPayload(
            "ContactPoints",
            2,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["ContactRef"] = "Youssef Tarek",
                ["Type"] = "email",
                ["Value"] = "Youssef Alt <Alt.Youssef@Club.Test>",
                ["IsPrimary"] = "نعم",
            },
            new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
            {
                ["ContactRef"] = savedPerson.ContactId,
            }
        );
        var badBoolCp = new DataExchangeRowPayload(
            "ContactPoints",
            3,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["ContactRef"] = "Youssef Tarek",
                ["Type"] = "Phone",
                ["Value"] = "01099988877",
                ["IsPrimary"] = "sometimes",
            },
            new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
            {
                ["ContactRef"] = savedPerson.ContactId,
            }
        );

        var cpValidation = await cpProvider.ValidateRowAsync(badBoolCp, cpCtx);
        cpValidation
            .Should()
            .Contain(e => e.ColumnKey == "IsPrimary" && e.ErrorCode == "INVALID_BOOLEAN");

        var cpExec = await cpProvider.ExecuteChunkAsync([newPrimaryRow, badBoolCp], cpCtx);
        cpExec.Outcomes.Count(o => o.Success && o.WasCreated).Should().Be(1);
        cpExec.Outcomes.Count(o => !o.Success).Should().Be(1);

        var emailPointsAfter = await contactDb
            .Set<ContactPoint>()
            .Where(c => c.ContactId == savedPerson.ContactId && c.Type == ContactPointType.Email)
            .ToListAsync();
        emailPointsAfter.Should().HaveCount(2);
        emailPointsAfter.Single(c => c.Value == "youssef@club.test").IsPrimary.Should().BeFalse();
        emailPointsAfter
            .Single(c => c.Value == "alt.youssef@club.test")
            .IsPrimary.Should()
            .BeTrue();
    }

    [Fact]
    public async Task Identity_UserAndUser_NormalizeDatesGenderContactsAndEnforceMaxLengths()
    {
        var tenantId = Guid.NewGuid();
        using var identityDb = CreateIdentityDb(tenantId);
        identityDb
            .Set<Tenant>()
            .Add(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Ahly Club",
                    Code = "ahly",
                }
            );
        await identityDb.SaveChangesAsync();

        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Hash(Arg.Any<string>()).Returns("HASHED_PW");
        var emailSender = Substitute.For<IEmailSender>();
        var urlResolver = Substitute.For<ITenantUrlResolver>();
        urlResolver
            .GetFrontendBaseUrlAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns("http://localhost:3000");

        var customerAccountProvider = new CustomerAccountDataExchangeProvider(
            identityDb,
            hasher,
            emailSender,
            urlResolver,
            NullLogger<CustomerAccountDataExchangeProvider>.Instance
        );

        var customerAccountCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Insert,
            [
                "Username",
                "Email",
                "FirstName",
                "LastName",
                "PhoneNumber",
                "BirthDate",
                "Gender",
                "IsActive",
            ],
            DataExchangeIdentityOnboardingMode.StagedPendingInvite
        );

        var goodCustomerAccount = new DataExchangeRowPayload(
            "Users",
            2,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Username"] = "athlete.one",
                ["Email"] = "Athlete <Athlete.One@Club.Test>",
                ["FirstName"] = "Karim",
                ["LastName"] = "Zaki",
                ["PhoneNumber"] = "٠١٠٢-٣٤٥-٦٧٨٩",
                ["BirthDate"] = "15/03/2001",
                ["Gender"] = "prefer not to say",
                ["IsActive"] = "نعم",
            },
            new()
        );
        var tooLongUser = new DataExchangeRowPayload(
            "Users",
            3,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Username"] = "bad.user",
                ["Email"] = new string('a', 95) + "@test.com", // 104 chars > 100
                ["PhoneNumber"] = "+20100123456789012345", // > 20 chars
                ["BirthDate"] = "invalid-date",
                ["IsActive"] = "maybe",
            },
            new()
        );

        var customerAccountVal = await customerAccountProvider.ValidateRowAsync(tooLongUser, customerAccountCtx);
        customerAccountVal.Should().Contain(e => e.ColumnKey == "Email");
        customerAccountVal.Should().Contain(e => e.ColumnKey == "PhoneNumber");
        customerAccountVal.Should().Contain(e => e.ColumnKey == "BirthDate");
        customerAccountVal
            .Should()
            .Contain(e => e.ColumnKey == "IsActive" && e.ErrorCode == "INVALID_BOOLEAN");

        var customerAccountExec = await customerAccountProvider.ExecuteChunkAsync([goodCustomerAccount, tooLongUser], customerAccountCtx);
        customerAccountExec.Outcomes.Count(o => o.Success && o.WasCreated).Should().Be(1);
        customerAccountExec.Outcomes.Count(o => !o.Success).Should().Be(1);

        var savedCustomerAccount = await identityDb.Set<CustomerAccount>().SingleAsync();
        savedCustomerAccount.Email.Should().Be("athlete.one@club.test");
        savedCustomerAccount.PhoneNumber.Should().Be("01023456789");
        savedCustomerAccount.BirthDate.Should().Be(new DateTime(2001, 3, 15, 0, 0, 0, DateTimeKind.Utc));
        savedCustomerAccount.Gender.Should().Be((int)Gender.PreferNotToSay);

        // User
        var roleRepo = Substitute.For<IRoleRepository>();
        var userRepo = Substitute.For<IUserRepository>();
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        var currentUser = new TestCurrentUser(tenantId);

        var userProvider = new UserDataExchangeProvider(
            identityDb,
            roleRepo,
            userRepo,
            currentUser,
            hasher,
            emailSender,
            urlResolver,
            localizer,
            NullLogger<UserDataExchangeProvider>.Instance
        );

        var userCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Insert,
            [
                "Username",
                "Email",
                "FirstName",
                "LastName",
                "PhoneNumber",
                "IsActive",
                "IsAvailableForOperations",
            ],
            DataExchangeIdentityOnboardingMode.StagedPendingInvite
        );

        var goodUser = new DataExchangeRowPayload(
            "Users",
            2,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Username"] = "ops.user",
                ["Email"] = "mailto:Ops.Admin@Club.Test",
                ["FirstName"] = "Nadia",
                ["LastName"] = "Saeed",
                ["PhoneNumber"] = "+20 100 777 8899",
                ["IsActive"] = "true",
                ["IsAvailableForOperations"] = "لا",
            },
            new()
        );
        var badUser = new DataExchangeRowPayload(
            "Users",
            3,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Username"] = "bad.user",
                ["Email"] = "ok@club.test",
                ["PhoneNumber"] = "+20100123456789012345", // > 20
                ["IsActive"] = "dunno",
                ["IsAvailableForOperations"] = "perhaps",
            },
            new()
        );

        var userVal = await userProvider.ValidateRowAsync(badUser, userCtx);
        userVal.Should().Contain(e => e.ColumnKey == "PhoneNumber");
        userVal
            .Should()
            .Contain(e => e.ColumnKey == "IsActive" && e.ErrorCode == "INVALID_BOOLEAN");
        userVal
            .Should()
            .Contain(e =>
                e.ColumnKey == "IsAvailableForOperations" && e.ErrorCode == "INVALID_BOOLEAN"
            );

        var userExec = await userProvider.ExecuteChunkAsync([goodUser, badUser], userCtx);
        userExec.Outcomes.Count(o => o.Success && o.WasCreated).Should().Be(1);
        userExec.Outcomes.Count(o => !o.Success).Should().Be(1);

        var savedUser = await identityDb
            .Set<global::Identity.Domain.Entities.User>()
            .SingleAsync();
        savedUser.Email.Should().Be("ops.admin@club.test");
        savedUser.PhoneNumber.Should().Be("+201007778899");
        savedUser.IsAvailableForOperations.Should().BeFalse();
    }

    [Fact]
    public async Task Orchestrator_CustomFieldRoundTrip_CrmLeadContactContactPointAndIdentityUser_WorksWithoutExplicitIdSelection()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = new TestCurrentUser(tenantId);
        using var crmDb = CreateCrmDb(tenantId, currentUser);
        using var contactDb = CreateContactDb(tenantId);
        using var identityDb = CreateIdentityDb(tenantId);

        // Seed parent Contact so contact.contact-point import has a valid ContactId
        var seededContact = new Contact
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Type = ContactType.Person,
            DisplayName = "Custom Field Contact Owner",
        };
        contactDb.Set<Contact>().Add(seededContact);
        await contactDb.SaveChangesAsync();

        var leadProvider = new CrmLeadDataExchangeProvider(
            crmDb,
            currentUser,
            new CrmRecordVisibilityPolicy(crmDb),
            CreateEmptyFls()
        );
        var cpProvider = new ContactPointDataExchangeProvider(contactDb);

        var hasher = Substitute.For<IPasswordHasher>();
        hasher.Hash(Arg.Any<string>()).Returns("HASHED");
        var emailSender = Substitute.For<IEmailSender>();
        var urlResolver = Substitute.For<ITenantUrlResolver>();
        urlResolver
            .GetFrontendBaseUrlAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns("http://localhost:3000");
        var customerAccountProvider = new CustomerAccountDataExchangeProvider(
            identityDb,
            hasher,
            emailSender,
            urlResolver,
            NullLogger<CustomerAccountDataExchangeProvider>.Instance
        );

        var cfBridge = new RecordingCustomFieldBridge();
        var (orchestrator, _, _) = BuildOrchestrator(
            tenantId,
            [leadProvider, cpProvider, customerAccountProvider],
            cfBridge,
            [
                new EntityTypeItem("crm.lead", "CRM", "Lead", "العميل المحتمل", "crm.leads"),
                new EntityTypeItem(
                    "contacts.contact-point",
                    "Contacts",
                    "Contact Point",
                    "نقطة الاتصال",
                    "contact-points"
                ),
                new EntityTypeItem(
                    "identity.customer-account",
                    "Identity",
                    "Customer Account",
                    "حساب العميل",
                    "customer-accounts"
                ),
            ],
            currentUser
        );

        // 1. crm.lead import + cf:Tier + selective export without "Id"
        await RoundTripCustomFieldAsync(
            orchestrator,
            entityKey: "crm.lead",
            headers: ["Title", "Email", "cf:Tier"],
            row: ["CF Deal", "mailto:CF.Lead@Club.Test", "VIP-Lead"],
            exportColumnsWithoutId: ["Email", "cf:Tier"],
            expectedMatchKey: "cf.lead@club.test",
            expectedCfValue: "VIP-Lead"
        );

        // 2. contact.contact-point import + cf:Tier + selective export without "Id"
        await RoundTripCustomFieldAsync(
            orchestrator,
            entityKey: "contacts.contact-point",
            headers: ["ContactRef", "Type", "Value", "IsPrimary", "cf:Tier"],
            row:
            [
                "Custom Field Contact Owner",
                "Email",
                "cf.cp@club.test",
                "true",
                "Verified-Channel",
            ],
            exportColumnsWithoutId: ["Value", "cf:Tier"],
            expectedMatchKey: "cf.cp@club.test",
            expectedCfValue: "Verified-Channel"
        );

        // 3. identity.customer-account import + cf:Tier + selective export without "Id"
        await RoundTripCustomFieldAsync(
            orchestrator,
            entityKey: "identity.customer-account",
            headers: ["Username", "Email", "cf:Tier"],
            row: ["cf.user", "cf.user@club.test", "Elite-Member"],
            exportColumnsWithoutId: ["Username", "cf:Tier"],
            expectedMatchKey: "cf.user",
            expectedCfValue: "Elite-Member"
        );
    }

    private static async Task RoundTripCustomFieldAsync(
        DataExchangeOrchestrator orchestrator,
        string entityKey,
        IReadOnlyList<string> headers,
        IReadOnlyList<string> row,
        IReadOnlyList<string> exportColumnsWithoutId,
        string expectedMatchKey,
        string expectedCfValue
    )
    {
        using var xlsx = BuildSingleSheetXlsx("Data", headers, [row]);
        var inspect = await orchestrator.InspectUploadAsync(
            entityKey,
            xlsx,
            $"{entityKey}.xlsx",
            multiSheet: false
        );
        inspect.IsSuccess.Should().BeTrue();

        var mappings = headers.Select(h => new DataExchangeColumnMapping(h, h)).ToArray();
        var importResult = await orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                inspect.Value.UploadId,
                "xlsx",
                $"{entityKey}.xlsx",
                entityKey,
                IsMultiSheet: false,
                DataExchangeImportMode.Insert,
                DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: null,
                Mappings: mappings,
                SheetMappings: null
            )
        );
        importResult.IsSuccess.Should().BeTrue();
        importResult
            .Value.CommittedRows.Should()
            .Be(1, because: $"{entityKey} custom-field import must commit cleanly");

        var export = await orchestrator.ExecuteExportAsync(
            new DataExchangeExportRequestDto(
                EntityKey: entityKey,
                Format: "xlsx",
                Locale: "en",
                Search: null,
                SelectedColumns: exportColumnsWithoutId,
                Filters: null
            )
        );
        export.IsSuccess.Should().BeTrue();

        var descResult = await orchestrator.GetEntityDescriptorAsync(entityKey);
        descResult.IsSuccess.Should().BeTrue();
        var matchCol = descResult.Value.Descriptor.Columns.First(c =>
            c.Key.Equals(exportColumnsWithoutId[0], StringComparison.OrdinalIgnoreCase)
        );
        var cfCol = descResult.Value.Descriptor.Columns.First(c =>
            c.Key.Equals("cf:Tier", StringComparison.OrdinalIgnoreCase)
        );
        var expectedMatchHeader = !string.IsNullOrWhiteSpace(matchCol.DisplayNameEn)
            ? matchCol.DisplayNameEn
            : matchCol.Key;
        var expectedCfHeader = !string.IsNullOrWhiteSpace(cfCol.DisplayNameEn)
            ? cfCol.DisplayNameEn
            : cfCol.Key;

        using var ms = new MemoryStream(export.Value.Bytes, writable: false);
        using var wb = new XLWorkbook(ms);
        var ws = wb.Worksheets.First();
        var exportedHeaders = new List<string>();
        var lastCol = ws.Row(1).LastCellUsed()?.Address.ColumnNumber ?? 0;
        for (var col = 1; col <= lastCol; col++)
            exportedHeaders.Add(ws.Cell(1, col).GetString());

        exportedHeaders.Should().Contain(expectedMatchHeader);
        exportedHeaders.Should().Contain(expectedCfHeader);

        var matchColIdx = exportedHeaders.IndexOf(expectedMatchHeader) + 1;
        var cfColIdx = exportedHeaders.IndexOf(expectedCfHeader) + 1;
        ws.Cell(2, matchColIdx).GetString().Should().Be(expectedMatchKey);
        ws.Cell(2, cfColIdx).GetString().Should().Be(expectedCfValue);
    }

    private static IRestrictedFieldsResolver CreateEmptyFls()
    {
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        return fls;
    }

    private static DataExchangeExecutionContext CreateContext(
        Guid tenantId,
        DataExchangeImportMode mode,
        IEnumerable<string> mappedFields,
        DataExchangeIdentityOnboardingMode onboardingMode =
            DataExchangeIdentityOnboardingMode.StagedPendingInvite,
        Guid? actorUserId = null
    ) =>
        new(
            TenantId: tenantId,
            ActorUserId: actorUserId ?? Guid.NewGuid(),
            JobId: Guid.NewGuid(),
            Mode: mode,
            MappedFields: mappedFields.ToHashSet(StringComparer.OrdinalIgnoreCase),
            OnboardingMode: onboardingMode,
            AllowCreateMissingLookups: false,
            TimeZoneId: null,
            CancellationToken: CancellationToken.None
        );

    private static PostgreSqlCRMDbContext CreateCrmDb(
        Guid tenantId,
        ICurrentUser? currentUser = null
    ) =>
        new(
            new DbContextOptionsBuilder<PostgreSqlCRMDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            currentUser ?? new TestCurrentUser(tenantId)
        );

    private static PostgreSqlContactsDbContext CreateContactDb(Guid tenantId) =>
        new(
            new DbContextOptionsBuilder<PostgreSqlContactsDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            new TestCurrentUser(tenantId)
        );

    private static PostgreSqlIdentityDbContext CreateIdentityDb(Guid tenantId) =>
        new(
            new DbContextOptionsBuilder<PostgreSqlIdentityDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            new TestCurrentUser(tenantId)
        );

    private static (
        DataExchangeOrchestrator Orchestrator,
        PostgreSqlDataTransferDbContext Db,
        InMemoryTestBlobStorage BlobStorage
    ) BuildOrchestrator(
        Guid tenantId,
        IEnumerable<IEntityDataExchangeProvider> providers,
        ICustomFieldBatchDataExchangeBridge customFieldBridge,
        IEnumerable<EntityTypeItem> registeredEntityTypes,
        ICurrentUser? actorUser = null
    )
    {
        var dbOpts = new DbContextOptionsBuilder<PostgreSqlDataTransferDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var currentUser = actorUser ?? new TestCurrentUser(tenantId);
        var db = new PostgreSqlDataTransferDbContext(
            dbOpts,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            currentUser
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

        var flsResolver = Substitute.For<IRestrictedFieldsResolver>();
        flsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));

        var entityTypeRegistry = Substitute.For<IEntityTypeRegistry>();
        entityTypeRegistry.IsRegistered(Arg.Any<string>()).Returns(false);
        foreach (var item in registeredEntityTypes)
        {
            entityTypeRegistry.IsRegistered(item.Key).Returns(true);
            entityTypeRegistry.Get(item.Key).Returns(item);
        }

        var blobStorage = new InMemoryTestBlobStorage();
        var orchestrator = new DataExchangeOrchestrator(
            db,
            providers,
            new SpreadsheetStreamEngine(),
            blobStorage,
            currentUser,
            featureChecker,
            quotaCounter,
            flsResolver,
            customFieldBridge,
            entityTypeRegistry,
            Substitute.For<IEntityLookupRegistry>(),
            Substitute.For<IAuditService>(),
            NullLogger<DataExchangeOrchestrator>.Instance
        );

        return (orchestrator, db, blobStorage);
    }

    private static MemoryStream BuildSingleSheetXlsx(
        string sheetName,
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<string>> rows
    )
    {
        var ms = new MemoryStream();
        using (var wb = new XLWorkbook())
        {
            var ws = wb.Worksheets.Add(sheetName);
            for (var c = 0; c < headers.Count; c++)
                ws.Cell(1, c + 1).Value = headers[c];

            for (var r = 0; r < rows.Count; r++)
            {
                for (var c = 0; c < rows[r].Count; c++)
                    ws.Cell(r + 2, c + 1).Value = rows[r][c];
            }

            wb.SaveAs(ms);
        }

        ms.Position = 0;
        return ms;
    }

    private sealed class RecordingCustomFieldBridge : ICustomFieldBatchDataExchangeBridge
    {
        private readonly Dictionary<
            (string EntityTypeKey, Guid OwnerId),
            Dictionary<string, string?>
        > _store = new();

        public Task<IReadOnlyList<DataExchangeColumnDescriptor>> GetCustomFieldColumnsAsync(
            string entityTypeKey,
            string permissionResource,
            CancellationToken ct = default
        ) =>
            Task.FromResult<IReadOnlyList<DataExchangeColumnDescriptor>>([
                new DataExchangeColumnDescriptor(
                    "cf:Tier",
                    "Tier",
                    "الفئة",
                    DataExchangeColumnType.String,
                    IsRequired: false
                ),
            ]);

        public Task<IReadOnlyList<DataExchangeRowValidationError>> ValidateBatchAsync(
            string entityTypeKey,
            string permissionResource,
            IReadOnlySet<string> mappedCustomFieldKeys,
            IReadOnlyList<CustomFieldBatchValidationItem> rows,
            CancellationToken ct = default
        ) => Task.FromResult<IReadOnlyList<DataExchangeRowValidationError>>([]);

        public Task<IReadOnlyList<DataExchangeRowValidationError>> ApplyBatchPatchAsync(
            string entityTypeKey,
            string permissionResource,
            IReadOnlySet<string> mappedCustomFieldKeys,
            IReadOnlyList<CustomFieldBatchRowInput> rows,
            CancellationToken ct = default
        )
        {
            foreach (var r in rows)
            {
                if (!_store.TryGetValue((entityTypeKey, r.OwnerEntityId), out var bag))
                {
                    bag = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                    _store[(entityTypeKey, r.OwnerEntityId)] = bag;
                }

                foreach (var key in mappedCustomFieldKeys)
                {
                    if (r.Values.TryGetValue(key, out var val))
                        bag[key] = val;
                }
            }

            return Task.FromResult<IReadOnlyList<DataExchangeRowValidationError>>([]);
        }

        public Task<
            IReadOnlyDictionary<Guid, IReadOnlyDictionary<string, string?>>
        > GetExportValuesBatchAsync(
            string entityTypeKey,
            string permissionResource,
            IReadOnlyCollection<Guid> ownerIds,
            IReadOnlySet<string> callerRestrictedFields,
            CancellationToken ct = default
        )
        {
            var result = new Dictionary<Guid, IReadOnlyDictionary<string, string?>>();
            foreach (var ownerId in ownerIds)
            {
                if (_store.TryGetValue((entityTypeKey, ownerId), out var bag))
                {
                    var copy = bag.Where(kv => !callerRestrictedFields.Contains(kv.Key))
                        .ToDictionary(
                            kv => kv.Key,
                            kv => kv.Value,
                            StringComparer.OrdinalIgnoreCase
                        );
                    result[ownerId] = copy;
                }
            }

            return Task.FromResult<IReadOnlyDictionary<Guid, IReadOnlyDictionary<string, string?>>>(
                result
            );
        }
    }

    private sealed class TestCurrentUser(Guid tenantId) : ICurrentUser
    {
        public Guid? Id { get; } = Guid.NewGuid();
        public string? Username => "tester";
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

    private sealed class InMemoryTestBlobStorage : IBlobStorage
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
        )
        {
            if (_store.TryGetValue((container, fileName), out var bytes))
                return Task.FromResult<Stream?>(new MemoryStream(bytes, writable: false));
            return Task.FromResult<Stream?>(null);
        }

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
