using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Contacts.Application.Abstractions;
using Contacts.Application.Commands;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using Contacts.Infrastructure.DataExchange;
using Contacts.Infrastructure.Persistence;
using Contacts.Infrastructure.Services;

namespace Contacts.Application.Tests.DataExchange;

public sealed class PartyKernelProviderAndFacadeHardeningTests
{
    private static PostgreSqlContactsDbContext CreatePartyDb(
        Guid tenantId,
        ICurrentUser? currentUser = null
    )
    {
        if (currentUser is null)
        {
            currentUser = Substitute.For<ICurrentUser>();
            currentUser.TenantId.Returns(tenantId);
            currentUser.ContextTenantId.Returns(tenantId);
            currentUser.EffectiveTenantId.Returns(tenantId);
            currentUser.IsAuthenticated.Returns(true);
            currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        }

        var options = new DbContextOptionsBuilder<PostgreSqlContactsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        return new PostgreSqlContactsDbContext(
            options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            currentUser
        );
    }

    private static DataExchangeExecutionContext CreateContext(
        Guid tenantId,
        DataExchangeImportMode mode,
        IEnumerable<string> mappedFields
    ) =>
        new(
            TenantId: tenantId,
            ActorUserId: Guid.NewGuid(),
            JobId: Guid.NewGuid(),
            Mode: mode,
            MappedFields: mappedFields.ToHashSet(StringComparer.OrdinalIgnoreCase),
            OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
            AllowCreateMissingLookups: false,
            TimeZoneId: null,
            CancellationToken: CancellationToken.None
        );

    [Fact]
    public async Task PartyContactPointDescriptor_DeclaresPolymorphicParentsAndCompositeNaturalKeys()
    {
        var tenantId = Guid.NewGuid();
        await using var db = CreatePartyDb(tenantId);
        var provider = new PartyContactPointDataExchangeProvider(db);

        var descriptor = await provider.GetDescriptorAsync(tenantId);

        var partyRefCol = descriptor.Columns.Single(c => c.Key == "ContactRef");
        partyRefCol.LookupEntityKey.Should().Be("party.person,party.organization");
        partyRefCol.IsNaturalKey.Should().BeTrue();

        descriptor.Columns.Single(c => c.Key == "Type").IsNaturalKey.Should().BeTrue();
        descriptor.Columns.Single(c => c.Key == "Value").IsNaturalKey.Should().BeTrue();
    }

    [Fact]
    public async Task PartyContactPointProvider_ResolvesPersonFullName_SupportsExternalKeyUpdate_AndExcludesRestrictedSearch()
    {
        var tenantId = Guid.NewGuid();
        await using var db = CreatePartyDb(tenantId);

        var personParty = new Contact
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Type = ContactType.Person,
            DisplayName = "Nickname Only",
        };
        var personProfile = new PersonProfile
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ContactId = personParty.Id,
            FullName = "Mahmoud El-Khatib",
        };
        db.Contacts.Add(personParty);
        db.PersonProfiles.Add(personProfile);
        await db.SaveChangesAsync();

        var provider = new PartyContactPointDataExchangeProvider(db);
        var insertCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Insert,
            ["ContactRef", "Type", "Value", "IsPrimary"]
        );
        var insertRow = new DataExchangeRowPayload(
            "ContactPoints",
            2,
            "CP-EXT-1",
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["ContactRef"] = "Mahmoud El-Khatib",
                ["Type"] = "Email",
                ["Value"] = "bibo@ahly.club",
                ["IsPrimary"] = "false",
            },
            new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
        );

        var insertRes = await provider.ExecuteChunkAsync([insertRow], insertCtx);
        insertRes.ConfirmedNewCount.Should().Be(1);
        var createdId = insertRes.Outcomes[0].EntityId!.Value;

        // Partial Update via ExternalKey without ContactRef/Type
        var updateCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Update,
            ["ExternalKey", "IsPrimary"]
        );
        var updateRow = new DataExchangeRowPayload(
            "ContactPoints",
            2,
            "CP-EXT-1",
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["ExternalKey"] = "CP-EXT-1",
                ["IsPrimary"] = "true",
            },
            new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
            {
                ["ExternalKey"] = createdId,
            }
        );

        var valErrors = await provider.ValidateRowAsync(updateRow, updateCtx);
        valErrors.Should().BeEmpty();

        var updateRes = await provider.ExecuteChunkAsync([updateRow], updateCtx);
        updateRes.Outcomes[0].Success.Should().BeTrue();
        var updatedCp = await db.ContactPoints.SingleAsync(c => c.Id == createdId);
        updatedCp.IsPrimary.Should().BeTrue();

        // Usage count ignores ambient tenant filter mismatch
        await using var otherUserDb = CreatePartyDb(Guid.NewGuid());
        otherUserDb.ContactPoints.Add(
            new ContactPoint
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ContactId = personParty.Id,
                Type = ContactPointType.Phone,
                Value = "+201001112233",
            }
        );
        await otherUserDb.SaveChangesAsync();
        var otherProvider = new PartyContactPointDataExchangeProvider(otherUserDb);
        (await otherProvider.GetCurrentUsageCountAsync(tenantId)).Should().Be(1);

        // Restricted field "Value" excluded from Search oracle
        var restrictedExport = new List<IReadOnlyDictionary<string, string?>>();
        await foreach (
            var row in provider.ExportRowsAsync(
                new DataExchangeExportQuery(
                    TenantId: tenantId,
                    Search: "bibo@ahly.club",
                    SelectedColumns: ["Id", "Type", "Value"],
                    Filters: null,
                    RestrictedFields: new HashSet<string>(
                        ["Value"],
                        StringComparer.OrdinalIgnoreCase
                    )
                )
            )
        )
        {
            restrictedExport.Add(row);
        }
        restrictedExport.Should().BeEmpty();
    }

    [Fact]
    public async Task PartyOrganizationProvider_SupportsExternalKeyAndDisplayNameUpdates_AndRestrictedSearch()
    {
        var tenantId = Guid.NewGuid();
        await using var db = CreatePartyDb(tenantId);

        var orgParty = new Contact
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Type = ContactType.Organization,
            DisplayName = "Zamalek SC Brand",
        };
        var orgProfile = new OrganizationProfile
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ContactId = orgParty.Id,
            LegalName = "Zamalek Sporting Club Legal",
        };
        db.Contacts.Add(orgParty);
        db.OrganizationProfiles.Add(orgProfile);
        await db.SaveChangesAsync();

        var orgProvider = new PartyOrganizationDataExchangeProvider(db);

        // Match via DisplayName fallback
        var updateByDisplayCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Update,
            ["LegalName", "TaxId"]
        );
        var rowByDisplay = new DataExchangeRowPayload(
            "Orgs",
            2,
            null,
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["LegalName"] = "Zamalek SC Brand",
                ["TaxId"] = "EG-TAX-900",
            },
            new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
        );
        var res1 = await orgProvider.ExecuteChunkAsync([rowByDisplay], updateByDisplayCtx);
        res1.Outcomes[0].Success.Should().BeTrue();
        (await db.OrganizationProfiles.SingleAsync(o => o.ContactId == orgParty.Id))
            .TaxId.Should()
            .Be("EG-TAX-900");

        // Partial update via ExternalKey without LegalName
        var updateByExtCtx = CreateContext(
            tenantId,
            DataExchangeImportMode.Update,
            ["ExternalKey", "Email"]
        );
        var rowByExt = new DataExchangeRowPayload(
            "Orgs",
            3,
            "ORG-EXT-9",
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["ExternalKey"] = "ORG-EXT-9",
                ["Email"] = "info@zamalek.sc",
            },
            new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
            {
                ["ExternalKey"] = orgParty.Id,
            }
        );
        (await orgProvider.ValidateRowAsync(rowByExt, updateByExtCtx)).Should().BeEmpty();
        var res2 = await orgProvider.ExecuteChunkAsync([rowByExt], updateByExtCtx);
        res2.Outcomes[0].Success.Should().BeTrue();
        (
            await db.ContactPoints.CountAsync(c =>
                c.ContactId == orgParty.Id && c.Value == "info@zamalek.sc"
            )
        )
            .Should()
            .Be(1);

        // Restricted Email search does not leak org
        var leaked = new List<IReadOnlyDictionary<string, string?>>();
        await foreach (
            var r in orgProvider.ExportRowsAsync(
                new DataExchangeExportQuery(
                    TenantId: tenantId,
                    Search: "info@zamalek.sc",
                    SelectedColumns: ["Id", "LegalName", "Email"],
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
    public async Task CreateOrganizationCommandHandler_IncrementsSharedQuotaCounter_WhenInjected()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(tenantId);

        var parties = Substitute.For<IContactRepository>();
        var orgs = Substitute.For<IPartyOrganizationRepository>();
        var receipts = Substitute.For<IPartyOrganizationCreateReceiptRepository>();
        var usage = Substitute.For<IPartyTenantUsageStore>();
        usage.TryReserveAsync(tenantId, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true);
        var uow = Substitute.For<IContactsUnitOfWork>();
        var features = Substitute.For<IFeatureChecker>();
        features
            .GetLimitAsync(
                tenantId,
                "Contacts.Contacts.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(10);
        var quotaCounter = Substitute.For<IQuotaCounterService>();

        var handler = new CreateOrganizationCommandHandler(
            parties,
            orgs,
            receipts,
            usage,
            uow,
            currentUser,
            features,
            quotaCounterService: quotaCounter
        );

        var res = await handler.Handle(
            new CreateOrganizationCommand("Al-Ittihad Club", "Ittihad"),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeTrue();
        await quotaCounter
            .Received(1)
            .IncrementUsedAsync(tenantId, QuotaResourceTypes.Contact, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CrmPartyWriteFacade_EnforcesPermissionAndQuota_BeforeCreatingParties()
    {
        var tenantId = Guid.NewGuid();
        var unauthorizedUser = Substitute.For<ICurrentUser>();
        unauthorizedUser.TenantId.Returns(tenantId);
        unauthorizedUser.ContextTenantId.Returns(tenantId);
        unauthorizedUser.EffectiveTenantId.Returns(tenantId);
        unauthorizedUser.IsAuthenticated.Returns(true);
        unauthorizedUser.IsSuperAdmin.Returns(false);
        unauthorizedUser.HasPermission(Arg.Any<string>()).Returns(false);

        await using var db = CreatePartyDb(tenantId, unauthorizedUser);
        var features = Substitute.For<IFeatureChecker>();
        features
            .GetLimitAsync(
                tenantId,
                "Contacts.Contacts.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(1);

        var facade = new CrmContactDirectoryWriteFacade(db, unauthorizedUser, features);
        var denied = await facade.EnsureContactsBatchAsync([
            new BatchContactEnsureRequestItem(
                2,
                "Organization",
                "Forbidden Org",
                null,
                null,
                null,
                null,
                "corr-1"
            ),
        ]);

        denied[2].ContactId.Should().Be(Guid.Empty);
        denied[2].ErrorCode.Should().Be("PARTY_FORBIDDEN");
        (await db.Contacts.CountAsync()).Should().Be(0);

        // Authorized CRM user hits Contact quota ceiling after 1 creation
        var crmUser = Substitute.For<ICurrentUser>();
        crmUser.TenantId.Returns(tenantId);
        crmUser.ContextTenantId.Returns(tenantId);
        crmUser.EffectiveTenantId.Returns(tenantId);
        crmUser.IsAuthenticated.Returns(true);
        crmUser.HasPermission("crm.accounts.create").Returns(true);

        await using var quotaDb = CreatePartyDb(tenantId, crmUser);
        var quotaFacade = new CrmContactDirectoryWriteFacade(quotaDb, crmUser, features);
        var quotaRes = await quotaFacade.EnsureContactsBatchAsync([
            new BatchContactEnsureRequestItem(
                2,
                "Organization",
                "Allowed Org 1",
                null,
                "a1@club.com",
                null,
                null,
                "corr-2"
            ),
            new BatchContactEnsureRequestItem(
                3,
                "Organization",
                "Over Quota Org 2",
                null,
                "a2@club.com",
                null,
                null,
                "corr-3"
            ),
        ]);

        quotaRes[2].ContactId.Should().NotBe(Guid.Empty);
        quotaRes[2].WasCreated.Should().BeTrue();
        quotaRes[3].ContactId.Should().Be(Guid.Empty);
        quotaRes[3].ErrorCode.Should().Be("PARTY_QUOTA_EXCEEDED");
        (await quotaDb.Contacts.CountAsync()).Should().Be(1);
    }
}
