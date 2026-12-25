using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using ClosedXML.Excel;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using Core.Infrastructure.Settings;
using Core.Infrastructure.Storage;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;
using CRM.Infrastructure.DataExchange;
using CRM.Infrastructure.Persistence;
using CRM.Infrastructure.Services;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence;
using CustomFields.Infrastructure.Persistence.Repositories;
using CustomFields.Infrastructure.Providers;
using CustomFields.Infrastructure.Services;
using DataTransfer.Application.Abstractions;
using DataTransfer.Application.DTOs;
using DataTransfer.Application.Queries;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;
using DataTransfer.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Services;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Entitlements.Infrastructure.Persistence.Repositories;
using Entitlements.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.DataExchange;
using Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Contacts.Infrastructure.DataExchange;
using Contacts.Infrastructure.Persistence;

namespace DataTransfer.Application.Tests;

/// <summary>
/// Step 3 Security, CustomFields Encryption, Shared Quota Pools, Multi-Lease Settlement,
/// Query Feature Gates, and Artifact Authorization tests for Enterprise Hardening Slices 1, 4 &amp; 5.
/// </summary>
public sealed class EnterpriseSecurityAndQuotaTests
{
    private const string RedactedSentinel = "[REDACTED]";

    // ═══════════════════════════════════════════════════════════════════════════
    // SLICE 1 — CustomFields Encryption, Export Decryption & Patch Errors
    // ═══════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task CustomFieldBridge_ApplyBatchPatchAsync_EnforcesActiveTenantEncryptionKeyAndEncryptsWithTenantSecret()
    {
        var tenantId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var currentUser = new ConfigurableCurrentUser(
            tenantId,
            permissions: ["custom-fields.view-sensitive"]
        );

        await using var cfDb = CreateCustomFieldsDb(tenantId, currentUser);
        var fieldDef = new CustomField
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = "crm.lead",
            Key = "passport_number",
            LabelEn = "Passport Number",
            LabelAr = "رقم جواز السفر",
            ValueType = CustomFieldValueType.Text,
            Sensitivity = FieldSensitivity.Confidential,
            IsActive = true,
            IsDeleted = false,
        };
        cfDb.CustomFields.Add(fieldDef);
        await cfDb.SaveChangesAsync();

        var fieldEncryption = CreateRealFieldEncryptionService();
        var bridge = CreateRealCustomFieldBridge(cfDb, currentUser, fieldEncryption);

        // Fail closed when no active CustomFieldTenantEncryptionKey is provisioned for confidential custom fields
        var missingKeyErrors = await bridge.ApplyBatchPatchAsync(
            entityTypeKey: "crm.lead",
            permissionResource: "crm.leads",
            mappedCustomFieldKeys: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "cf:passport_number",
            },
            rows:
            [
                new CustomFieldBatchRowInput(
                    RowNumber: 2,
                    OwnerEntityId: ownerId,
                    Values: new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["cf:passport_number"] = "SECRET-PASS-99",
                    }
                ),
            ]
        );
        missingKeyErrors
            .Should()
            .ContainSingle(e => e.ErrorCode == "CUSTOM_FIELDS_ENCRYPTION_KEY_REQUIRED");

        // Provision active tenant BYOK key -> encryption and export decryption succeed
        const string rawTenantSecret = "tenant-secret-key-for-confidential-cf-test";
        cfDb.Set<CustomFieldTenantEncryptionKey>()
            .Add(
                new CustomFieldTenantEncryptionKey
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    TenantCode = "TENANT_BYOK",
                    Status = EncryptionKeyStatus.Active,
                    ActiveVersion = 1,
                    EncryptedTenantSecret = fieldEncryption.EncryptTenantSecret(rawTenantSecret),
                }
            );
        await cfDb.SaveChangesAsync();

        var errors = await bridge.ApplyBatchPatchAsync(
            entityTypeKey: "crm.lead",
            permissionResource: "crm.leads",
            mappedCustomFieldKeys: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "cf:passport_number",
            },
            rows:
            [
                new CustomFieldBatchRowInput(
                    RowNumber: 2,
                    OwnerEntityId: ownerId,
                    Values: new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["cf:passport_number"] = "SECRET-PASS-99",
                    }
                ),
            ]
        );

        errors.Should().BeEmpty();

        var persisted = await cfDb
            .CustomFieldValues.AsNoTracking()
            .SingleAsync(v => v.OwnerEntityId == ownerId && v.CustomFieldId == fieldDef.Id);

        persisted.ValueText.Should().NotBeNullOrWhiteSpace();
        persisted.ValueText.Should().NotBe("SECRET-PASS-99");
        persisted.ValueText.Should().NotContain("SECRET-PASS-99");
        fieldEncryption.IsEncrypted(persisted.ValueText).Should().BeTrue();
        fieldEncryption
            .Decrypt(
                persisted.ValueText!,
                tenantId,
                "TENANT_BYOK",
                ownerId,
                fieldDef.Id,
                customTenantSecret: rawTenantSecret
            )
            .Should()
            .Be("SECRET-PASS-99");

        var exported = await bridge.GetExportValuesBatchAsync(
            "crm.lead",
            "crm.leads",
            [ownerId],
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        );
        exported[ownerId]["cf:passport_number"].Should().Be("SECRET-PASS-99");
    }

    [Theory]
    [InlineData("custom-fields.view-sensitive")]
    public async Task CustomFieldBridge_GetExportValuesBatchAsync_AuthorizedCaller_DecryptsWithoutMutatingTrackedEntity(
        string grantedSensitivePermission
    )
    {
        var tenantId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var currentUser = new ConfigurableCurrentUser(
            tenantId,
            permissions: [grantedSensitivePermission]
        );

        await using var cfDb = CreateCustomFieldsDb(tenantId, currentUser);
        var fieldDef = new CustomField
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EntityTypeKey = "crm.lead",
            Key = "passport_number",
            LabelEn = "Passport Number",
            LabelAr = "رقم جواز السفر",
            ValueType = CustomFieldValueType.Text,
            Sensitivity = FieldSensitivity.Confidential,
            IsActive = true,
            IsDeleted = false,
        };
        var fieldEncryption = CreateRealFieldEncryptionService();
        var encryptedCiphertext = fieldEncryption.Encrypt(
            "CONFIDENTIAL-VIP-42",
            tenantId,
            "default",
            ownerId,
            fieldDef.Id,
            tenantVersion: null,
            customTenantSecret: null
        );

        var trackedValue = new CustomFieldValue
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            CustomFieldId = fieldDef.Id,
            EntityTypeKey = "crm.lead",
            OwnerEntityId = ownerId,
            ValueText = encryptedCiphertext,
            IsDeleted = false,
        };
        cfDb.CustomFields.Add(fieldDef);
        cfDb.CustomFieldValues.Add(trackedValue);
        await cfDb.SaveChangesAsync();

        var bridge = CreateRealCustomFieldBridge(cfDb, currentUser, fieldEncryption);
        var exported = await bridge.GetExportValuesBatchAsync(
            "crm.lead",
            "crm.leads",
            [ownerId],
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        );

        exported.Should().ContainKey(ownerId);
        exported[ownerId]["cf:passport_number"].Should().Be("CONFIDENTIAL-VIP-42");

        // Decryption must operate on detached clones and never mutate tracked EF entities.
        trackedValue.ValueText.Should().Be(encryptedCiphertext);
        fieldEncryption.IsEncrypted(trackedValue.ValueText).Should().BeTrue();
        cfDb.Entry(trackedValue).State.Should().Be(EntityState.Unchanged);
    }

    [Fact]
    public async Task CustomFieldBridge_GetExportValuesBatchAsync_UnauthorizedOrDecryptionFailure_ReturnsRedactedWithoutCrashing()
    {
        var tenantId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();

        var fieldDef = new CustomField
        {
            Id = fieldId,
            TenantId = tenantId,
            EntityTypeKey = "crm.lead",
            Key = "passport_number",
            LabelEn = "Passport Number",
            LabelAr = "رقم جواز السفر",
            ValueType = CustomFieldValueType.Text,
            Sensitivity = FieldSensitivity.Confidential,
            IsActive = true,
            IsDeleted = false,
        };
        var realEncryption = CreateRealFieldEncryptionService();
        var ciphertext = realEncryption.Encrypt(
            "TOP-SECRET-77",
            tenantId,
            "default",
            ownerId,
            fieldId,
            tenantVersion: null,
            customTenantSecret: null
        );

        // 1. Unauthorized caller (no custom-fields.view-sensitive) -> confidential field omitted
        var unauthorizedUser = new ConfigurableCurrentUser(
            tenantId,
            permissions: ["crm.leads.view"]
        );
        await using (var cfDbUnauthorized = CreateCustomFieldsDb(tenantId, unauthorizedUser))
        {
            cfDbUnauthorized.CustomFields.Add(fieldDef);
            cfDbUnauthorized.CustomFieldValues.Add(
                new CustomFieldValue
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CustomFieldId = fieldId,
                    EntityTypeKey = "crm.lead",
                    OwnerEntityId = ownerId,
                    ValueText = ciphertext,
                    IsDeleted = false,
                }
            );
            await cfDbUnauthorized.SaveChangesAsync();

            var bridgeUnauthorized = CreateRealCustomFieldBridge(
                cfDbUnauthorized,
                unauthorizedUser,
                realEncryption
            );
            var exportedUnauthorized = await bridgeUnauthorized.GetExportValuesBatchAsync(
                "crm.lead",
                "crm.leads",
                [ownerId],
                new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            );
            exportedUnauthorized
                .GetValueOrDefault(ownerId)
                ?.Should()
                .NotContainKey("cf:passport_number");
        }

        // 2. Authorized caller, but decryption throws -> catches gracefully and omits unreadable confidential field
        var authorizedUser = new ConfigurableCurrentUser(
            tenantId,
            permissions: ["custom-fields.view-sensitive"]
        );
        await using var cfDbFailing = CreateCustomFieldsDb(tenantId, authorizedUser);
        cfDbFailing.CustomFields.Add(
            new CustomField
            {
                Id = fieldId,
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                Key = "passport_number",
                LabelEn = "Passport Number",
                LabelAr = "رقم جواز السفر",
                ValueType = CustomFieldValueType.Text,
                Sensitivity = FieldSensitivity.Confidential,
                IsActive = true,
                IsDeleted = false,
            }
        );
        cfDbFailing.CustomFieldValues.Add(
            new CustomFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                CustomFieldId = fieldId,
                EntityTypeKey = "crm.lead",
                OwnerEntityId = ownerId,
                ValueText = ciphertext,
                IsDeleted = false,
            }
        );
        await cfDbFailing.SaveChangesAsync();

        var failingEncryption = Substitute.For<IFieldEncryptionService>();
        failingEncryption.IsEncrypted(Arg.Any<string?>()).Returns(true);
        failingEncryption
            .When(e =>
                e.Decrypt(
                    Arg.Any<string>(),
                    Arg.Any<Guid>(),
                    Arg.Any<string>(),
                    Arg.Any<Guid>(),
                    Arg.Any<Guid>(),
                    Arg.Any<string?>()
                )
            )
            .Do(_ => throw new InvalidOperationException("Simulated keyring failure"));

        var bridgeFailing = CreateRealCustomFieldBridge(
            cfDbFailing,
            authorizedUser,
            failingEncryption
        );
        var exportedFailing = await bridgeFailing.GetExportValuesBatchAsync(
            "crm.lead",
            "crm.leads",
            [ownerId],
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        );
        exportedFailing.Should().ContainKey(ownerId);
        exportedFailing[ownerId].Should().NotContainKey("cf:passport_number");
    }

    [Fact]
    public async Task ExecuteImportAsync_WhenApplyBatchPatchAsyncFails_SurfacesRejectedRowWithRedactedCustomFieldCells()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = new ConfigurableCurrentUser(
            tenantId,
            permissions:
            [
                "datatransfer.jobs.view",
                "datatransfer.jobs.manage",
                "crm.leads.read",
                "crm.leads.view",
                "crm.leads.import",
                "crm.leads.create",
                "crm.leads.update",
                "custom-fields.view-sensitive",
            ]
        );

        await using var cfDb = CreateCustomFieldsDb(tenantId, currentUser);
        cfDb.CustomFields.Add(
            new CustomField
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = "crm.lead",
                Key = "passport_number",
                LabelEn = "Passport Number",
                LabelAr = "رقم جواز السفر",
                ValueType = CustomFieldValueType.Text,
                Sensitivity = FieldSensitivity.Confidential,
                IsActive = true,
                IsDeleted = false,
            }
        );
        cfDb.Set<CustomFieldTenantEncryptionKey>()
            .Add(
                new CustomFieldTenantEncryptionKey
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    TenantCode = "TENANT_FAIL",
                    Status = EncryptionKeyStatus.Active,
                    ActiveVersion = 1,
                    EncryptedTenantSecret = "encrypted-tenant-secret",
                }
            );
        await cfDb.SaveChangesAsync();

        var failingEncryption = Substitute.For<IFieldEncryptionService>();
        failingEncryption
            .DecryptTenantSecret(Arg.Any<string>(), Arg.Any<int>())
            .Returns("plaintext-tenant-secret");
        failingEncryption
            .Encrypt(
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<int?>(),
                Arg.Any<string?>(),
                Arg.Any<int?>()
            )
            .Returns(_ => throw new InvalidOperationException("Simulated encryption KMS failure"));

        var realCfBridge = CreateRealCustomFieldBridge(cfDb, currentUser, failingEncryption);

        await using var dtDb = CreateDataTransferDb(tenantId, currentUser);
        await using var crmDb = CreateCrmDb(tenantId, currentUser);
        var leadProvider = new CrmLeadDataExchangeProvider(
            crmDb,
            currentUser,
            new CrmRecordVisibilityPolicy(crmDb),
            CreateEmptyFls()
        );

        var (orchestrator, _, _) = BuildOrchestrator(
            tenantId: tenantId,
            currentUser: currentUser,
            dtDb: dtDb,
            providers: [leadProvider],
            customFieldBridge: realCfBridge,
            registeredEntityTypes:
            [
                new EntityTypeItem("crm.lead", "CRM", "Lead", "العميل المحتمل", "crm.leads"),
            ]
        );

        const string rawSecret = "TOP-SECRET-PASSPORT-888";
        using var xlsx = BuildSingleSheetXlsx(
            "Leads",
            ["Title", "Email", "Passport Number"],
            [
                ["VIP Expansion Deal", "vip.lead@club.test", rawSecret],
            ]
        );

        var inspect = await orchestrator.InspectUploadAsync(
            "crm.lead",
            xlsx,
            "leads-cf-fail.xlsx",
            multiSheet: false
        );
        inspect.IsSuccess.Should().BeTrue(inspect.Error?.Message);

        var mappings = new[]
        {
            new DataExchangeColumnMapping("Title", "Title"),
            new DataExchangeColumnMapping("Email", "Email"),
            new DataExchangeColumnMapping("Passport Number", "cf:passport_number"),
        };

        var execute = await orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                UploadId: inspect.Value.UploadId,
                Format: "xlsx",
                OriginalFileName: "leads-cf-fail.xlsx",
                EntityKey: "crm.lead",
                IsMultiSheet: false,
                Mode: DataExchangeImportMode.Insert,
                OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: null,
                Mappings: mappings,
                SheetMappings: null
            )
        );

        execute.IsSuccess.Should().BeTrue(execute.Error?.Message);
        execute.Value.RejectedRows.Should().BeGreaterThanOrEqualTo(1);
        execute.Value.HasRejectedWorkbook.Should().BeTrue();
        execute.Value.RejectedDownloadPath.Should().NotBeNullOrWhiteSpace();

        var artifact = await orchestrator.DownloadArtifactAsync(execute.Value.JobId, "rejected");
        artifact.IsSuccess.Should().BeTrue(artifact.Error?.Message);

        await using var downloadedStream = artifact.Value.Content;
        using var rejectedWorkbook = new XLWorkbook(downloadedStream);
        var sheet = rejectedWorkbook.Worksheets.First();
        var lastCol = sheet.LastColumnUsed()!.ColumnNumber();
        var lastRow = sheet.LastRowUsed()!.RowNumber();
        lastRow.Should().BeGreaterThanOrEqualTo(2);

        var headers = Enumerable
            .Range(1, lastCol)
            .ToDictionary(
                c => sheet.Cell(1, c).GetString(),
                c => c,
                StringComparer.OrdinalIgnoreCase
            );

        headers.Should().ContainKeys("_ErrorCode", "Passport Number");
        var errCol = headers["_ErrorCode"];
        var secretCol = headers["Passport Number"];

        var dataRows = Enumerable.Range(2, lastRow - 1).ToList();
        dataRows
            .Should()
            .Contain(r => sheet.Cell(r, errCol).GetString() == "CUSTOM_FIELD_PERSISTENCE_FAILED");
        dataRows
            .Should()
            .AllSatisfy(r => sheet.Cell(r, secretCol).GetString().Should().Be(RedactedSentinel));

        foreach (var ws in rejectedWorkbook.Worksheets)
        {
            foreach (var cell in ws.CellsUsed())
            {
                cell.GetString().Should().NotContain(rawSecret);
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // SLICE 4 — Quota Resource Mapping, Provisioning & Multi-Lease Settlement
    // ═══════════════════════════════════════════════════════════════════════════

    [Fact]
    public async Task QuotaCounterProvisioner_And_DataExchangeProviders_CoverCanonicalResourcesAndFeatureKeys()
    {
        QuotaCounterProvisioner
            .QuotaFeatureMap.Should()
            .BeEquivalentTo(
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Identity.Users.MaxPerTenant"] = QuotaResourceTypes.User,
                    ["Identity.CustomerAccounts.MaxPerTenant"] = QuotaResourceTypes.CustomerAccount,
                    ["Identity.Roles.MaxPerTenant"] = QuotaResourceTypes.Role,
                    ["Tenancy.MaxDirectChildren"] = QuotaResourceTypes.SubTenant,
                    ["Identity.UserGroups.MaxPerTenant"] = QuotaResourceTypes.UserGroup,
                    ["CRM.MaxLeads"] = QuotaResourceTypes.CrmLead,
                    ["CRM.MaxOpportunities"] = QuotaResourceTypes.CrmOpportunity,
                    ["Contacts.Contacts.MaxPerTenant"] = QuotaResourceTypes.Contact,
                    ["Integrations.ApiKeys.MaxPerTenant"] = QuotaResourceTypes.ApiKey,
                    ["Venue.MaxReservationsPerMonth"] = QuotaResourceTypes.Reservation,
                }
            );

        var tenantId = Guid.NewGuid();
        var currentUser = new ConfigurableCurrentUser(tenantId);

        await using var identityDb = CreateIdentityDb(tenantId, currentUser);
        await using var crmDb = CreateCrmDb(tenantId, currentUser);
        await using var partyDb = CreatePartyDb(tenantId, currentUser);

        var userProvider = new CustomerAccountDataExchangeProvider(
            identityDb,
            Substitute.For<IPasswordHasher>(),
            Substitute.For<IEmailSender>(),
            Substitute.For<ITenantUrlResolver>(),
            NullLogger<CustomerAccountDataExchangeProvider>.Instance
        );
        var emptyFls = CreateEmptyFls();
        var visibilityPolicy = new CrmRecordVisibilityPolicy(crmDb);
        var leadProvider = new CrmLeadDataExchangeProvider(
            crmDb,
            currentUser,
            visibilityPolicy,
            emptyFls
        );
        var oppProvider = new CrmOpportunityDataExchangeProvider(
            crmDb,
            Substitute.For<ICrmPipelineRepository>(),
            Substitute.For<ICrmContactDirectoryReadService>(),
            null,
            currentUser,
            visibilityPolicy,
            emptyFls
        );
        var personProvider = new PersonProfileDataExchangeProvider(partyDb);
        var orgProvider = new OrganizationProfileDataExchangeProvider(partyDb);

        var userDesc = await userProvider.GetDescriptorAsync(tenantId);
        var leadDesc = await leadProvider.GetDescriptorAsync(tenantId);
        var oppDesc = await oppProvider.GetDescriptorAsync(tenantId);
        var personDesc = await personProvider.GetDescriptorAsync(tenantId);
        var orgDesc = await orgProvider.GetDescriptorAsync(tenantId);

        userDesc.QuotaResourceType.Should().Be(QuotaResourceTypes.CustomerAccount);
        leadDesc.QuotaResourceType.Should().Be(QuotaResourceTypes.CrmLead);
        oppDesc.QuotaResourceType.Should().Be(QuotaResourceTypes.CrmOpportunity);
        personDesc.QuotaResourceType.Should().Be(QuotaResourceTypes.Contact);
        orgDesc.QuotaResourceType.Should().Be(QuotaResourceTypes.Contact);

        // Shared resource pool invariant across Party siblings
        personDesc.QuotaResourceType.Should().Be(orgDesc.QuotaResourceType);

        foreach (
            var resource in new[]
            {
                userDesc.QuotaResourceType!,
                leadDesc.QuotaResourceType!,
                oppDesc.QuotaResourceType!,
                personDesc.QuotaResourceType!,
                orgDesc.QuotaResourceType!,
            }
        )
        {
            QuotaCounterProvisioner.QuotaFeatureMap.Values.Should().Contain(resource);
        }
    }

    [Fact]
    public async Task QuotaCounterService_EnsureCounterAsync_CreatesAndUpdatesCeilingIdempotently_WhilePreservingUsage()
    {
        var tenantId = Guid.NewGuid();
        await using var quotaHarness = new InMemoryQuotaHarness(tenantId);

        // 1. Initial provisioning creates row with Max=5, Used=2, Reserved=0
        await quotaHarness.Service.EnsureCounterAsync(
            tenantId,
            QuotaResourceTypes.Contact,
            maxLimit: 5,
            currentUsed: 2
        );
        var initial = await quotaHarness.ReadCounterAsync(tenantId, QuotaResourceTypes.Contact);
        initial.Should().NotBeNull();
        initial!.Max.Should().Be(5);
        initial.Used.Should().Be(2);
        initial.Reserved.Should().Be(0);

        // 2. Re-provisioning updates ceiling (Max=8) while preserving non-zero existing Used=2
        await quotaHarness.Service.EnsureCounterAsync(
            tenantId,
            QuotaResourceTypes.Contact,
            maxLimit: 8,
            currentUsed: 99
        );
        var updated = await quotaHarness.ReadCounterAsync(tenantId, QuotaResourceTypes.Contact);
        updated.Should().NotBeNull();
        updated!.Max.Should().Be(8);
        updated.Used.Should().Be(2);
        updated.Reserved.Should().Be(0);

        // 3. Provisioning another resource at Used=0 then supplying currentUsed=3 backfills initial usage once
        await quotaHarness.Service.EnsureCounterAsync(
            tenantId,
            QuotaResourceTypes.CrmLead,
            maxLimit: 10,
            currentUsed: 0
        );
        await quotaHarness.Service.EnsureCounterAsync(
            tenantId,
            QuotaResourceTypes.CrmLead,
            maxLimit: 12,
            currentUsed: 3
        );
        await quotaHarness.Service.EnsureCounterAsync(
            tenantId,
            QuotaResourceTypes.CrmLead,
            maxLimit: 12,
            currentUsed: 44
        );
        var leadCounter = await quotaHarness.ReadCounterAsync(tenantId, QuotaResourceTypes.CrmLead);
        leadCounter.Should().NotBeNull();
        leadCounter!.Max.Should().Be(12);
        leadCounter.Used.Should().Be(3);

        var rowCount = await quotaHarness.CountCountersAsync(tenantId, QuotaResourceTypes.Contact);
        rowCount.Should().Be(1);

        // 4. Verify real QuotaCounterRepository.EnsureCounterAsync creates row idempotently against EF EntitlementsDbContext
        var currentUser = new ConfigurableCurrentUser(tenantId);
        await using var entitlementsDb = new PostgreSqlEntitlementsDbContext(
            new DbContextOptionsBuilder<PostgreSqlEntitlementsDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            currentUser
        );
        var realRepo = new QuotaCounterRepository(
            entitlementsDb,
            NullLogger<QuotaCounterRepository>.Instance
        );
        await realRepo.EnsureCounterAsync(
            tenantId,
            QuotaResourceTypes.CustomerAccount,
            maxLimit: 25,
            currentUsed: 7
        );
        // When Reserved == 0, EnsureCounterAsync reconciles Used to live currentUsed (99)
        await realRepo.EnsureCounterAsync(
            tenantId,
            QuotaResourceTypes.CustomerAccount,
            maxLimit: 25,
            currentUsed: 99
        );

        var efCounter = await entitlementsDb
            .QuotaCounters.AsNoTracking()
            .IgnoreQueryFilters()
            .SingleAsync(c =>
                c.TenantId == tenantId && c.ResourceType == QuotaResourceTypes.CustomerAccount
            );
        efCounter.Max.Should().Be(25);
        efCounter.Used.Should().Be(99);
        efCounter.Reserved.Should().Be(0);
        efCounter.PoolMax.Should().Be(-1);
    }

    [Fact]
    public async Task SharedQuotaPool_PartyPersonAndOrganization_MultiSheetDryRunAndImport_AggregatesSiblingSheets()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = new ConfigurableCurrentUser(tenantId);
        await using var quotaHarness = new InMemoryQuotaHarness(tenantId);
        await quotaHarness.Service.EnsureCounterAsync(
            tenantId,
            QuotaResourceTypes.Contact,
            maxLimit: 3,
            currentUsed: 0
        );

        await using var dtDb = CreateDataTransferDb(tenantId, currentUser);
        await using var partyDb = CreatePartyDb(tenantId, currentUser);
        var personProvider = new PersonProfileDataExchangeProvider(partyDb);
        var orgProvider = new OrganizationProfileDataExchangeProvider(partyDb);

        var (orchestrator, featureChecker, _) = BuildOrchestrator(
            tenantId: tenantId,
            currentUser: currentUser,
            dtDb: dtDb,
            providers: [personProvider, orgProvider],
            quotaCounter: quotaHarness.Service,
            registeredEntityTypes:
            [
                new EntityTypeItem("contacts.person", "Contacts", "Person", "شخص", "party.persons"),
                new EntityTypeItem(
                    "contacts.organization",
                    "Contacts",
                    "Organization",
                    "منظمة",
                    "party.organizations"
                ),
            ]
        );
        featureChecker
            .GetLimitAsync(
                tenantId,
                "Contacts.Contacts.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(3);

        // A. Over combined pool limit: 2 Organizations + 2 People = 4 > ceiling 3
        using (
            var overLimitWb = BuildPartyMultiSheetWorkbook(
                orgRows:
                [
                    ["Ahly Holding", "org1@ahly.test"],
                    ["Zamalek Sports Co", "org2@ahly.test"],
                ],
                personRows:
                [
                    ["Kareem Ali", "p1@ahly.test"],
                    ["Tarek Said", "p2@ahly.test"],
                ]
            )
        )
        {
            var inspectOver = await orchestrator.InspectUploadAsync(
                "contacts.organization",
                overLimitWb,
                "party-over.xlsx",
                multiSheet: true
            );
            inspectOver.IsSuccess.Should().BeTrue(inspectOver.Error?.Message);

            var overMappings = BuildMappingsFromInspect(
                inspectOver.Value.Sheets,
                DataExchangeImportMode.Insert
            );
            var dryRunOver = await orchestrator.DryRunAsync(
                new DataExchangeDryRunRequestDto(
                    UploadId: inspectOver.Value.UploadId,
                    Format: "xlsx",
                    EntityKey: "contacts.organization",
                    IsMultiSheet: true,
                    Mode: DataExchangeImportMode.Insert,
                    OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                    AllowCreateMissingLookups: false,
                    TimeZoneId: null,
                    Mappings: null,
                    SheetMappings: overMappings
                )
            );
            dryRunOver.IsSuccess.Should().BeTrue(dryRunOver.Error?.Message);
            dryRunOver.Value.CanExecute.Should().BeFalse();
            dryRunOver.Value.QuotaPassed.Should().BeFalse();
            dryRunOver.Value.QuotaDenialReason.Should().NotBeNullOrWhiteSpace();
            dryRunOver
                .Value.SheetSummaries.Should()
                .AllSatisfy(s => s.QuotaDenialReason.Should().NotBeNullOrWhiteSpace());

            var execOver = await orchestrator.ExecuteImportAsync(
                new DataExchangeExecuteImportRequestDto(
                    UploadId: inspectOver.Value.UploadId,
                    Format: "xlsx",
                    OriginalFileName: "party-over.xlsx",
                    EntityKey: "contacts.organization",
                    IsMultiSheet: true,
                    Mode: DataExchangeImportMode.Insert,
                    OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                    AllowCreateMissingLookups: false,
                    TimeZoneId: null,
                    Mappings: null,
                    SheetMappings: overMappings
                )
            );
            execOver.IsFailure.Should().BeTrue();
            execOver.Error!.Code.Should().Be("DataTransfer.QuotaExceeded");

            var counterAfterBlocked = await quotaHarness.ReadCounterAsync(
                tenantId,
                QuotaResourceTypes.Contact
            );
            counterAfterBlocked!.Used.Should().Be(0);
            counterAfterBlocked.Reserved.Should().Be(0);
        }

        // B. Within combined pool limit: 1 Organization + 2 People = 3 == ceiling 3
        using (
            var withinLimitWb = BuildPartyMultiSheetWorkbook(
                orgRows:
                [
                    ["Ahly Holding", "org1@ahly.test"],
                ],
                personRows:
                [
                    ["Kareem Ali", "p1@ahly.test"],
                    ["Tarek Said", "p2@ahly.test"],
                ]
            )
        )
        {
            var inspectWithin = await orchestrator.InspectUploadAsync(
                "contacts.organization",
                withinLimitWb,
                "party-within.xlsx",
                multiSheet: true
            );
            inspectWithin.IsSuccess.Should().BeTrue(inspectWithin.Error?.Message);

            var withinMappings = BuildMappingsFromInspect(
                inspectWithin.Value.Sheets,
                DataExchangeImportMode.Insert
            );
            var dryRunWithin = await orchestrator.DryRunAsync(
                new DataExchangeDryRunRequestDto(
                    UploadId: inspectWithin.Value.UploadId,
                    Format: "xlsx",
                    EntityKey: "contacts.organization",
                    IsMultiSheet: true,
                    Mode: DataExchangeImportMode.Insert,
                    OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                    AllowCreateMissingLookups: false,
                    TimeZoneId: null,
                    Mappings: null,
                    SheetMappings: withinMappings
                )
            );
            dryRunWithin.IsSuccess.Should().BeTrue(dryRunWithin.Error?.Message);
            dryRunWithin.Value.CanExecute.Should().BeTrue();
            dryRunWithin.Value.QuotaPassed.Should().BeTrue();
            dryRunWithin.Value.QuotaDenialReason.Should().BeNull();

            var execWithin = await orchestrator.ExecuteImportAsync(
                new DataExchangeExecuteImportRequestDto(
                    UploadId: inspectWithin.Value.UploadId,
                    Format: "xlsx",
                    OriginalFileName: "party-within.xlsx",
                    EntityKey: "contacts.organization",
                    IsMultiSheet: true,
                    Mode: DataExchangeImportMode.Insert,
                    OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                    AllowCreateMissingLookups: false,
                    TimeZoneId: null,
                    Mappings: null,
                    SheetMappings: withinMappings
                )
            );
            execWithin.IsSuccess.Should().BeTrue(execWithin.Error?.Message);
            execWithin.Value.CommittedRows.Should().Be(3);

            var counterAfterCommit = await quotaHarness.ReadCounterAsync(
                tenantId,
                QuotaResourceTypes.Contact
            );
            counterAfterCommit!.Used.Should().Be(3);
            counterAfterCommit.Reserved.Should().Be(0);

            var leases = await quotaHarness.ReadLeasesAsync(tenantId, QuotaResourceTypes.Contact);
            leases.Should().ContainSingle(l => l.Status == "Reconciled" && l.ReservedCount == 3);
        }
    }

    [Fact]
    public async Task MultiLeaseImport_RollsBackFirstLeaseOnSecondPoolFailure_AndReconcilesOnPartialCommit()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = new ConfigurableCurrentUser(tenantId);
        await using var quotaHarness = new InMemoryQuotaHarness(tenantId);

        // Pool 1 (crm_lead): plenty of room; Pool 2 (crm_opportunity): 0 remaining
        await quotaHarness.Service.EnsureCounterAsync(
            tenantId,
            QuotaResourceTypes.CrmLead,
            maxLimit: 5,
            currentUsed: 0
        );
        await quotaHarness.Service.EnsureCounterAsync(
            tenantId,
            QuotaResourceTypes.CrmOpportunity,
            maxLimit: 1,
            currentUsed: 1
        );

        await using var dtDb = CreateDataTransferDb(tenantId, currentUser);
        await using var crmDb = CreateCrmDb(tenantId, currentUser);
        SeedDefaultPipeline(crmDb, tenantId, out var pipelineRepo);

        var emptyFls = CreateEmptyFls();
        var visibilityPolicy = new CrmRecordVisibilityPolicy(crmDb);
        var leadProvider = new CrmLeadDataExchangeProvider(
            crmDb,
            currentUser,
            visibilityPolicy,
            emptyFls
        );
        var oppProvider = new CrmOpportunityDataExchangeProvider(
            crmDb,
            pipelineRepo,
            Substitute.For<ICrmContactDirectoryReadService>(),
            null,
            currentUser,
            visibilityPolicy,
            emptyFls
        );

        var (orchestrator, featureChecker, _) = BuildOrchestrator(
            tenantId: tenantId,
            currentUser: currentUser,
            dtDb: dtDb,
            providers: [leadProvider, oppProvider],
            quotaCounter: quotaHarness.Service,
            registeredEntityTypes:
            [
                new EntityTypeItem("crm.lead", "CRM", "Lead", "العميل المحتمل", "crm.leads"),
                new EntityTypeItem(
                    "crm.opportunity",
                    "CRM",
                    "Opportunity",
                    "الفرصة البيعية",
                    "crm.opportunities"
                ),
            ]
        );
        featureChecker
            .GetLimitAsync(tenantId, "CRM.MaxLeads", Arg.Any<CancellationToken>())
            .Returns(5);
        featureChecker
            .GetLimitAsync(tenantId, "CRM.MaxOpportunities", Arg.Any<CancellationToken>())
            .Returns(1);

        // 1. Second-pool reserve failure rolls back first lease to Reserved=0, Used=0
        using (
            var wbBlocked = BuildLeadAndOpportunityWorkbook(
                leadRows:
                [
                    ["Lead Alpha", "alpha@club.test", "Alpha Co", "New"],
                    ["Lead Beta", "beta@club.test", "Beta Co", "New"],
                ],
                oppRows:
                [
                    ["Opp Overflow", "NewBusiness", "15000", "USD"],
                ]
            )
        )
        {
            var inspect = await orchestrator.InspectUploadAsync(
                "crm.lead",
                wbBlocked,
                "multi-pool-fail.xlsx",
                multiSheet: true
            );
            inspect.IsSuccess.Should().BeTrue(inspect.Error?.Message);

            var sheetMappings = BuildMappingsFromInspect(
                inspect.Value.Sheets,
                DataExchangeImportMode.Insert
            );
            var failedExec = await orchestrator.ExecuteImportAsync(
                new DataExchangeExecuteImportRequestDto(
                    UploadId: inspect.Value.UploadId,
                    Format: "xlsx",
                    OriginalFileName: "multi-pool-fail.xlsx",
                    EntityKey: "crm.lead",
                    IsMultiSheet: true,
                    Mode: DataExchangeImportMode.Insert,
                    OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                    AllowCreateMissingLookups: false,
                    TimeZoneId: null,
                    Mappings: null,
                    SheetMappings: sheetMappings
                )
            );
            failedExec.IsFailure.Should().BeTrue();
            failedExec.Error!.Code.Should().Be("DataTransfer.QuotaExceeded");

            var leadAfterRollback = await quotaHarness.ReadCounterAsync(
                tenantId,
                QuotaResourceTypes.CrmLead
            );
            leadAfterRollback!.Used.Should().Be(0);
            leadAfterRollback.Reserved.Should().Be(0);

            var oppAfterRollback = await quotaHarness.ReadCounterAsync(
                tenantId,
                QuotaResourceTypes.CrmOpportunity
            );
            oppAfterRollback!.Used.Should().Be(1);
            oppAfterRollback.Reserved.Should().Be(0);
        }

        // 2. Raise opportunity ceiling and test partial commit settlement across BOTH pools:
        //    Leads: 2 valid + 1 invalid email (= 3 estimated, 2 confirmed)
        //    Opportunities: 1 valid + 1 invalid money (= 2 estimated, 1 confirmed)
        await quotaHarness.Service.EnsureCounterAsync(
            tenantId,
            QuotaResourceTypes.CrmOpportunity,
            maxLimit: 5,
            currentUsed: 1
        );
        featureChecker
            .GetLimitAsync(tenantId, "CRM.MaxOpportunities", Arg.Any<CancellationToken>())
            .Returns(5);

        using var wbPartial = BuildLeadAndOpportunityWorkbook(
            leadRows:
            [
                ["Lead One", "one@club.test", "One Co", "New"],
                ["Lead Two", "two@club.test", "Two Co", "New"],
                ["Bad Email Lead", "not-an-email", "Broken Co", "New"],
            ],
            oppRows:
            [
                ["Valid Deal", "NewBusiness", "25000", "EGP"],
                ["Bad Amount Deal", "Renewal", "invalid-money", "EGP"],
            ]
        );

        var inspectPartial = await orchestrator.InspectUploadAsync(
            "crm.lead",
            wbPartial,
            "multi-pool-partial.xlsx",
            multiSheet: true
        );
        inspectPartial.IsSuccess.Should().BeTrue(inspectPartial.Error?.Message);

        var partialMappings = BuildMappingsFromInspect(
            inspectPartial.Value.Sheets,
            DataExchangeImportMode.Insert
        );
        var partialExec = await orchestrator.ExecuteImportAsync(
            new DataExchangeExecuteImportRequestDto(
                UploadId: inspectPartial.Value.UploadId,
                Format: "xlsx",
                OriginalFileName: "multi-pool-partial.xlsx",
                EntityKey: "crm.lead",
                IsMultiSheet: true,
                Mode: DataExchangeImportMode.Insert,
                OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                AllowCreateMissingLookups: false,
                TimeZoneId: null,
                Mappings: null,
                SheetMappings: partialMappings
            )
        );
        partialExec.IsSuccess.Should().BeTrue(partialExec.Error?.Message);
        partialExec.Value.Status.Should().Be(DataTransferJobStatus.CompletedWithErrors);
        partialExec.Value.CommittedRows.Should().Be(3);
        partialExec.Value.RejectedRows.Should().Be(2);

        // Both pools settle exact confirmed counts and release all unused reserved slots
        var finalLeadCounter = await quotaHarness.ReadCounterAsync(
            tenantId,
            QuotaResourceTypes.CrmLead
        );
        finalLeadCounter!.Used.Should().Be(2);
        finalLeadCounter.Reserved.Should().Be(0);

        var finalOppCounter = await quotaHarness.ReadCounterAsync(
            tenantId,
            QuotaResourceTypes.CrmOpportunity
        );
        finalOppCounter!.Used.Should().Be(2); // initial 1 + 1 newly committed
        finalOppCounter.Reserved.Should().Be(0);
    }

    [Fact]
    public async Task MultiLeaseQueuedJob_MissingSourceBlobAndMidRunCancellation_RollBackAllLeasesInEnvelope()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = new ConfigurableCurrentUser(tenantId);
        await using var quotaHarness = new InMemoryQuotaHarness(tenantId);
        await quotaHarness.Service.EnsureCounterAsync(
            tenantId,
            QuotaResourceTypes.CrmLead,
            maxLimit: 1000,
            currentUsed: 0
        );
        await quotaHarness.Service.EnsureCounterAsync(
            tenantId,
            QuotaResourceTypes.CrmOpportunity,
            maxLimit: 1000,
            currentUsed: 0
        );

        // Scenario A: Real queued >250 row multi-lease job whose staging blob goes missing before execution
        await using (var dtDb = CreateDataTransferDb(tenantId, currentUser))
        await using (var crmDb = CreateCrmDb(tenantId, currentUser))
        {
            SeedDefaultPipeline(crmDb, tenantId, out var pipelineRepo);
            var emptyFls = CreateEmptyFls();
            var visibilityPolicy = new CrmRecordVisibilityPolicy(crmDb);
            var leadProvider = new CrmLeadDataExchangeProvider(
                crmDb,
                currentUser,
                visibilityPolicy,
                emptyFls
            );
            var oppProvider = new CrmOpportunityDataExchangeProvider(
                crmDb,
                pipelineRepo,
                Substitute.For<ICrmContactDirectoryReadService>(),
                null,
                currentUser,
                visibilityPolicy,
                emptyFls
            );

            var (orchestrator, featureChecker, blobStorage) = BuildOrchestrator(
                tenantId: tenantId,
                currentUser: currentUser,
                dtDb: dtDb,
                providers: [leadProvider, oppProvider],
                quotaCounter: quotaHarness.Service,
                registeredEntityTypes:
                [
                    new EntityTypeItem("crm.lead", "CRM", "Lead", "العميل المحتمل", "crm.leads"),
                    new EntityTypeItem(
                        "crm.opportunity",
                        "CRM",
                        "Opportunity",
                        "الفرصة البيعية",
                        "crm.opportunities"
                    ),
                ]
            );
            featureChecker
                .GetLimitAsync(tenantId, "CRM.MaxLeads", Arg.Any<CancellationToken>())
                .Returns(1000);
            featureChecker
                .GetLimitAsync(tenantId, "CRM.MaxOpportunities", Arg.Any<CancellationToken>())
                .Returns(1000);

            using var largeWb = BuildLargeLeadAndOpportunityWorkbook(leadCount: 251, oppCount: 5);
            var inspect = await orchestrator.InspectUploadAsync(
                "crm.lead",
                largeWb,
                "queued-missing-blob.xlsx",
                multiSheet: true
            );
            inspect.IsSuccess.Should().BeTrue(inspect.Error?.Message);

            var mappings = BuildMappingsFromInspect(
                inspect.Value.Sheets,
                DataExchangeImportMode.Insert
            );
            var enqueue = await orchestrator.ExecuteImportAsync(
                new DataExchangeExecuteImportRequestDto(
                    UploadId: inspect.Value.UploadId,
                    Format: "xlsx",
                    OriginalFileName: "queued-missing-blob.xlsx",
                    EntityKey: "crm.lead",
                    IsMultiSheet: true,
                    Mode: DataExchangeImportMode.Insert,
                    OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                    AllowCreateMissingLookups: false,
                    TimeZoneId: null,
                    Mappings: null,
                    SheetMappings: mappings
                )
            );
            enqueue.IsSuccess.Should().BeTrue(enqueue.Error?.Message);
            enqueue.Value.Status.Should().Be(DataTransferJobStatus.Queued);

            // Confirm BOTH pools hold active reservations before worker execution
            (await quotaHarness.ReadCounterAsync(tenantId, QuotaResourceTypes.CrmLead))!
                .Reserved.Should()
                .Be(251);
            (await quotaHarness.ReadCounterAsync(tenantId, QuotaResourceTypes.CrmOpportunity))!
                .Reserved.Should()
                .Be(5);

            var queuedJob = await dtDb
                .Jobs.IgnoreQueryFilters()
                .SingleAsync(j => j.Id == enqueue.Value.JobId);
            await blobStorage.DeleteAsync("data-transfer", queuedJob.SourceBlobKey!);

            var processed = await orchestrator.ProcessSingleJobAsync(queuedJob.Id);
            processed.Should().BeTrue(); // Claimed & transitioned to Failed (not Cancelled)

            var failedJob = await dtDb
                .Jobs.AsNoTracking()
                .IgnoreQueryFilters()
                .SingleAsync(j => j.Id == queuedJob.Id);
            failedJob.Status.Should().Be(DataTransferJobStatus.Failed);

            (await quotaHarness.ReadCounterAsync(tenantId, QuotaResourceTypes.CrmLead))!
                .Reserved.Should()
                .Be(0);
            (await quotaHarness.ReadCounterAsync(tenantId, QuotaResourceTypes.CrmOpportunity))!
                .Reserved.Should()
                .Be(0);
        }

        // Scenario B: Mid-run cancellation cancels linked token before commits -> BOTH leases roll back to 0
        await using (var dtDb = CreateDataTransferDb(tenantId, currentUser))
        await using (var crmDb = CreateCrmDb(tenantId, currentUser))
        {
            SeedDefaultPipeline(crmDb, tenantId, out var pipelineRepo);
            var cancelRegistry = new TestCancellationRegistry();
            Guid targetJobId = Guid.Empty;

            var emptyFls = CreateEmptyFls();
            var visibilityPolicy = new CrmRecordVisibilityPolicy(crmDb);
            var innerLeadProvider = new CrmLeadDataExchangeProvider(
                crmDb,
                currentUser,
                visibilityPolicy,
                emptyFls
            );
            var cancellingLeadProvider = new CancellingOnFirstChunkProvider(innerLeadProvider, () =>
                cancelRegistry.RequestCancel(targetJobId)
            );
            var oppProvider = new CrmOpportunityDataExchangeProvider(
                crmDb,
                pipelineRepo,
                Substitute.For<ICrmContactDirectoryReadService>(),
                null,
                currentUser,
                visibilityPolicy,
                emptyFls
            );

            var (orchestrator, featureChecker, _) = BuildOrchestrator(
                tenantId: tenantId,
                currentUser: currentUser,
                dtDb: dtDb,
                providers: [cancellingLeadProvider, oppProvider],
                quotaCounter: quotaHarness.Service,
                cancellationRegistry: cancelRegistry,
                registeredEntityTypes:
                [
                    new EntityTypeItem("crm.lead", "CRM", "Lead", "العميل المحتمل", "crm.leads"),
                    new EntityTypeItem(
                        "crm.opportunity",
                        "CRM",
                        "Opportunity",
                        "الفرصة البيعية",
                        "crm.opportunities"
                    ),
                ]
            );
            featureChecker
                .GetLimitAsync(tenantId, "CRM.MaxLeads", Arg.Any<CancellationToken>())
                .Returns(1000);
            featureChecker
                .GetLimitAsync(tenantId, "CRM.MaxOpportunities", Arg.Any<CancellationToken>())
                .Returns(1000);

            using var largeWb = BuildLargeLeadAndOpportunityWorkbook(leadCount: 251, oppCount: 5);
            var inspect = await orchestrator.InspectUploadAsync(
                "crm.lead",
                largeWb,
                "queued-cancel.xlsx",
                multiSheet: true
            );
            inspect.IsSuccess.Should().BeTrue(inspect.Error?.Message);

            var mappings = BuildMappingsFromInspect(
                inspect.Value.Sheets,
                DataExchangeImportMode.Insert
            );
            var enqueue = await orchestrator.ExecuteImportAsync(
                new DataExchangeExecuteImportRequestDto(
                    UploadId: inspect.Value.UploadId,
                    Format: "xlsx",
                    OriginalFileName: "queued-cancel.xlsx",
                    EntityKey: "crm.lead",
                    IsMultiSheet: true,
                    Mode: DataExchangeImportMode.Insert,
                    OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                    AllowCreateMissingLookups: false,
                    TimeZoneId: null,
                    Mappings: null,
                    SheetMappings: mappings
                )
            );
            enqueue.IsSuccess.Should().BeTrue(enqueue.Error?.Message);
            targetJobId = enqueue.Value.JobId;

            (await quotaHarness.ReadCounterAsync(tenantId, QuotaResourceTypes.CrmLead))!
                .Reserved.Should()
                .Be(251);
            (await quotaHarness.ReadCounterAsync(tenantId, QuotaResourceTypes.CrmOpportunity))!
                .Reserved.Should()
                .Be(5);

            var processed = await orchestrator.ProcessSingleJobAsync(targetJobId);
            processed.Should().BeFalse();

            var cancelledJob = await dtDb
                .Jobs.AsNoTracking()
                .IgnoreQueryFilters()
                .SingleAsync(j => j.Id == targetJobId);
            cancelledJob.Status.Should().Be(DataTransferJobStatus.Cancelled);

            (await quotaHarness.ReadCounterAsync(tenantId, QuotaResourceTypes.CrmLead))!
                .Reserved.Should()
                .Be(0);
            (await quotaHarness.ReadCounterAsync(tenantId, QuotaResourceTypes.CrmOpportunity))!
                .Reserved.Should()
                .Be(0);
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // SLICE 5 — Query Feature Gates & DownloadArtifactAsync RBAC / Traversal
    // ═══════════════════════════════════════════════════════════════════════════

    [Fact]
    public void AllDataTransferQueries_ImplementIRequireFeature_WithCanonicalFeatureNames()
    {
        var queryAssembly = typeof(ListDataExchangeEntitiesQuery).Assembly;
        var queryTypes = queryAssembly
            .GetTypes()
            .Where(t =>
                t.Namespace == typeof(ListDataExchangeEntitiesQuery).Namespace
                && !t.IsAbstract
                && t.Name.EndsWith("Query", StringComparison.Ordinal)
            )
            .OrderBy(t => t.Name, StringComparer.Ordinal)
            .ToList();

        queryTypes.Should().HaveCount(10);
        queryTypes
            .Should()
            .AllSatisfy(t =>
                typeof(IRequireFeature)
                    .IsAssignableFrom(t)
                    .Should()
                    .BeTrue(
                        $"{t.Name} must implement IRequireFeature so FeatureCheckBehavior enforces tenant entitlements"
                    )
            );

        IRequireFeature[] instances =
        [
            new ListDataExchangeEntitiesQuery(),
            new GetDataExchangeDescriptorQuery("crm.lead"),
            new GenerateDataExchangeTemplateQuery("crm.lead"),
            new DryRunDataExchangeQuery(
                new DataExchangeDryRunRequestDto(
                    Guid.NewGuid(),
                    "xlsx",
                    "crm.lead",
                    false,
                    DataExchangeImportMode.Upsert,
                    DataExchangeIdentityOnboardingMode.StagedPendingInvite,
                    false,
                    null,
                    null,
                    null
                )
            ),
            new ListDataExchangePresetsQuery(),
            new ListDataTransferJobsQuery(),
            new GetDataTransferJobQuery(Guid.NewGuid()),
            new DownloadDataExchangeArtifactQuery(Guid.NewGuid(), "rejected"),
            new GetReportCatalogQuery(),
            new DownloadReportJobQuery(Guid.NewGuid()),
        ];

        instances
            .Select(q => q.GetType().FullName!)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray()
            .Should()
            .Equal(
                queryTypes
                    .Select(t => t.FullName!)
                    .OrderBy(n => n, StringComparer.Ordinal)
                    .ToArray()
            );

        foreach (var q in instances)
        {
            var expectedFeature =
                q is DryRunDataExchangeQuery ? "DataTransfer.Import" : "DataTransfer.Access";
            q.RequiredFeatureName.Should().Be(expectedFeature);
        }
    }

    [Fact]
    public async Task DownloadArtifactAsync_EnforcesFeatureGates_EntityPermissions_TenantIsolation_AndTraversalSafety()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        var activeUser = new ConfigurableCurrentUser(tenantA);
        await using var dtDb = CreateDataTransferDb(tenantA, activeUser);
        var provider = new TestArtifactProvider();

        var (orchestrator, featureChecker, blobStorage) = BuildOrchestrator(
            tenantId: tenantA,
            currentUser: activeUser,
            dtDb: dtDb,
            providers: [provider]
        );

        var exportBlobKey = $"export/{tenantA:N}/{Guid.NewGuid():N}.xlsx";
        var rejectedBlobKey = $"rejected/{tenantA:N}/{Guid.NewGuid():N}.xlsx";
        await using (var dummy = new MemoryStream([1, 2, 3]))
            await blobStorage.UploadAsync("data-transfer", exportBlobKey, dummy);
        await using (var dummy = new MemoryStream([4, 5, 6]))
            await blobStorage.UploadAsync("data-transfer", rejectedBlobKey, dummy);

        var exportJob = new DataTransferJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            Kind = DataTransferJobKind.Export,
            EntityKey = "test.player",
            FileFormat = "xlsx",
            Status = DataTransferJobStatus.Completed,
            ExportBlobKey = exportBlobKey,
            ExpiresAtUtc = DateTime.UtcNow.AddHours(24),
        };
        var rejectedJob = new DataTransferJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            Kind = DataTransferJobKind.Import,
            EntityKey = "test.player",
            FileFormat = "xlsx",
            Status = DataTransferJobStatus.CompletedWithErrors,
            RejectedBlobKey = rejectedBlobKey,
            ExpiresAtUtc = DateTime.UtcNow.AddHours(24),
        };
        dtDb.Jobs.AddRange(exportJob, rejectedJob);
        await dtDb.SaveChangesAsync();

        // 1. Missing tenant context
        activeUser.SetTenant(null);
        var noTenantRes = await orchestrator.DownloadArtifactAsync(exportJob.Id, "export");
        noTenantRes.IsFailure.Should().BeTrue();
        noTenantRes.Error!.Code.Should().Be("DataTransfer.TenantRequired");

        // 2. Cross-tenant IDOR check (Tenant B cannot access Tenant A job)
        activeUser.SetTenant(tenantB);
        activeUser.SetAllPermissions();
        var crossTenantRes = await orchestrator.DownloadArtifactAsync(exportJob.Id, "export");
        crossTenantRes.IsFailure.Should().BeTrue();
        crossTenantRes.Error!.Code.Should().Be("DataTransfer.JobNotFound");

        // Restore Tenant A context for remaining checks
        activeUser.SetTenant(tenantA);

        // 3. Missing datatransfer.jobs.view
        activeUser.SetPermissions(["test.view", "test.export"]);
        var missingJobsView = await orchestrator.DownloadArtifactAsync(exportJob.Id, "export");
        missingJobsView.IsFailure.Should().BeTrue();
        missingJobsView.Error!.Code.Should().Be("DataTransfer.Forbidden");

        // 4. Disabled feature gates (DataTransfer.Export / DataTransfer.Import)
        activeUser.SetAllPermissions();
        featureChecker
            .IsEnabledAsync(tenantA, "DataTransfer.Export", Arg.Any<CancellationToken>())
            .Returns(false);
        var exportDisabled = await orchestrator.DownloadArtifactAsync(exportJob.Id, "export");
        exportDisabled.IsFailure.Should().BeTrue();
        exportDisabled.Error!.Code.Should().Be("DataTransfer.FeatureDisabled");
        featureChecker
            .IsEnabledAsync(tenantA, "DataTransfer.Export", Arg.Any<CancellationToken>())
            .Returns(true);

        featureChecker
            .IsEnabledAsync(tenantA, "DataTransfer.Import", Arg.Any<CancellationToken>())
            .Returns(false);
        var importDisabled = await orchestrator.DownloadArtifactAsync(rejectedJob.Id, "rejected");
        importDisabled.IsFailure.Should().BeTrue();
        importDisabled.Error!.Code.Should().Be("DataTransfer.FeatureDisabled");
        featureChecker
            .IsEnabledAsync(tenantA, "DataTransfer.Import", Arg.Any<CancellationToken>())
            .Returns(true);

        // 5. Entity PBAC missing: test.view / test.export / test.import
        activeUser.SetPermissions(["datatransfer.jobs.view", "test.export", "test.import"]);
        var missingView = await orchestrator.DownloadArtifactAsync(exportJob.Id, "export");
        missingView.IsFailure.Should().BeTrue();
        missingView.Error!.Code.Should().Be("DataTransfer.Forbidden");

        activeUser.SetPermissions(["datatransfer.jobs.view", "test.view"]);
        var missingExportPerm = await orchestrator.DownloadArtifactAsync(exportJob.Id, "export");
        missingExportPerm.IsFailure.Should().BeTrue();
        missingExportPerm.Error!.Code.Should().Be("DataTransfer.Forbidden");

        var missingImportPerm = await orchestrator.DownloadArtifactAsync(
            rejectedJob.Id,
            "rejected"
        );
        missingImportPerm.IsFailure.Should().BeTrue();
        missingImportPerm.Error!.Code.Should().Be("DataTransfer.Forbidden");

        // 6. Traversal artifactKind inputs are rejected fail-closed and never touch blob storage
        activeUser.SetAllPermissions();
        var traversalResult = await orchestrator.DownloadArtifactAsync(
            rejectedJob.Id,
            "../../etc/passwd"
        );
        traversalResult.IsFailure.Should().BeTrue();
        traversalResult.Error!.Code.Should().Be("DataTransfer.InvalidArtifactKind");
        blobStorage
            .RequestedKeys.Should()
            .NotContain(k => k.Contains("..", StringComparison.Ordinal));

        // 7. Physical LocalBlobStorage rejects traversal paths fail-closed and preserves tenant sub-path isolation
        var tempRoot = Path.Combine(
            Path.GetTempPath(),
            $"scripe-blob-traversal-{Guid.NewGuid():N}"
        );
        Directory.CreateDirectory(tempRoot);
        try
        {
            var hostEtcDir = Path.Combine(tempRoot, "etc");
            Directory.CreateDirectory(hostEtcDir);
            await File.WriteAllTextAsync(Path.Combine(hostEtcDir, "passwd"), "HOST_CANARY");

            var env = Substitute.For<IWebHostEnvironment>();
            env.ContentRootPath.Returns(tempRoot);
            var localStorage = new LocalBlobStorage(
                Options.Create(new BlobStorageSettings { Provider = "Local", BasePath = "blobs" }),
                env,
                NullLogger<LocalBlobStorage>.Instance
            );

            var outsideReadAct = async () =>
                await localStorage.DownloadAsync("data-transfer", "../../etc/passwd");
            await outsideReadAct.Should().ThrowAsync<System.Security.SecurityException>();

            var uploadTraversalAct = async () =>
            {
                await using var ms = new MemoryStream([1, 2, 3]);
                await localStorage.UploadAsync("data-transfer", "..\\..\\secret.txt", ms);
            };
            await uploadTraversalAct.Should().ThrowAsync<System.Security.SecurityException>();
            File.Exists(Path.Combine(tempRoot, "secret.txt")).Should().BeFalse();

            var emptySegmentAct = async () =>
                await localStorage.DownloadAsync("data-transfer", "../../");
            await emptySegmentAct.Should().ThrowAsync<System.Security.SecurityException>();

            var tenantAId = Guid.NewGuid();
            var tenantBId = Guid.NewGuid();
            await using (var msA = new MemoryStream([10, 20]))
                await localStorage.UploadAsync(
                    "data-transfer",
                    $"staging/{tenantAId:N}/file.xlsx",
                    msA
                );
            await using (var msB = new MemoryStream([30, 40]))
                await localStorage.UploadAsync(
                    "data-transfer",
                    $"staging/{tenantBId:N}/file.xlsx",
                    msB
                );

            File.Exists(
                    Path.Combine(
                        tempRoot,
                        "blobs",
                        "data-transfer",
                        "staging",
                        tenantAId.ToString("N"),
                        "file.xlsx"
                    )
                )
                .Should()
                .BeTrue();
            File.Exists(
                    Path.Combine(
                        tempRoot,
                        "blobs",
                        "data-transfer",
                        "staging",
                        tenantBId.ToString("N"),
                        "file.xlsx"
                    )
                )
                .Should()
                .BeTrue();
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task DownloadArtifactAsync_EnforcesFlsAliasExpansion_AndIgnoresImportOnlyAliasRestrictions()
    {
        var tenantId = Guid.NewGuid();
        var user = new ConfigurableCurrentUser(tenantId);
        await using var dtDb = CreateDataTransferDb(tenantId, user);
        var provider = new AliasedFlsArtifactProvider();

        var flsResolver = Substitute.For<IRestrictedFieldsResolver>();
        var restrictedFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        flsResolver
            .GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
                Task.FromResult(
                    new HashSet<string>(restrictedFields, StringComparer.OrdinalIgnoreCase)
                )
            );

        var (orchestrator, _, blobStorage) = BuildOrchestrator(
            tenantId,
            user,
            dtDb,
            [provider],
            restrictedFieldsResolver: flsResolver
        );

        var exportBlobKey = $"export/{tenantId:N}/{Guid.NewGuid():N}.xlsx";
        await using (var dummy = new MemoryStream([1, 2, 3]))
            await blobStorage.UploadAsync("data-transfer", exportBlobKey, dummy);

        var unrestrictedCreator = new DataTransferActorSnapshot(
            UserId: Guid.NewGuid(),
            Username: "creator",
            IsAdmin: true,
            IsSuperAdmin: false,
            IsSystemProtectedAdmin: false,
            ClaimTenantId: tenantId,
            ContextTenantId: tenantId,
            TenantHierarchyPath: null,
            IncludeChildTenants: false,
            IpAddress: null,
            UserAgent: null,
            Roles: [],
            Permissions: new HashSet<string>(
                ["datatransfer.jobs.view", "crm.opportunities.view", "crm.opportunities.export"],
                StringComparer.OrdinalIgnoreCase
            ),
            IsMembershipContext: false,
            RestrictedFields: new Dictionary<string, List<string>>(
                StringComparer.OrdinalIgnoreCase
            ),
            PermissionScopes: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            CanViewSensitiveCustomFields: false
        );

        var selectedExportJob = new DataTransferJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Kind = DataTransferJobKind.Export,
            EntityKey = AliasedFlsArtifactProvider.Key,
            FileFormat = "xlsx",
            Status = DataTransferJobStatus.Completed,
            ExportBlobKey = exportBlobKey,
            ExpiresAtUtc = DateTime.UtcNow.AddHours(24),
            MappingJson = System.Text.Json.JsonSerializer.Serialize(
                new DataExchangeExportRequestDto(
                    AliasedFlsArtifactProvider.Key,
                    "xlsx",
                    SelectedColumns: ["ExpectedCloseDate"]
                ),
                new System.Text.Json.JsonSerializerOptions(
                    System.Text.Json.JsonSerializerDefaults.Web
                )
            ),
            ActorSnapshotJson = System.Text.Json.JsonSerializer.Serialize(
                unrestrictedCreator,
                new System.Text.Json.JsonSerializerOptions(
                    System.Text.Json.JsonSerializerDefaults.Web
                )
            ),
        };

        var fullExportJob = new DataTransferJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Kind = DataTransferJobKind.Export,
            EntityKey = AliasedFlsArtifactProvider.Key,
            FileFormat = "xlsx",
            Status = DataTransferJobStatus.Completed,
            ExportBlobKey = exportBlobKey,
            ExpiresAtUtc = DateTime.UtcNow.AddHours(24),
            ActorSnapshotJson = System.Text.Json.JsonSerializer.Serialize(
                unrestrictedCreator,
                new System.Text.Json.JsonSerializerOptions(
                    System.Text.Json.JsonSerializerDefaults.Web
                )
            ),
        };

        var creatorRestrictedByOtherAlias = unrestrictedCreator with
        {
            RestrictedFields = new Dictionary<string, List<string>>(
                StringComparer.OrdinalIgnoreCase
            )
            {
                ["crm.opportunities"] = ["target_close_date"],
            },
        };
        var creatorRedactedJob = new DataTransferJob
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Kind = DataTransferJobKind.Export,
            EntityKey = AliasedFlsArtifactProvider.Key,
            FileFormat = "xlsx",
            Status = DataTransferJobStatus.Completed,
            ExportBlobKey = exportBlobKey,
            ExpiresAtUtc = DateTime.UtcNow.AddHours(24),
            MappingJson = selectedExportJob.MappingJson,
            ActorSnapshotJson = System.Text.Json.JsonSerializer.Serialize(
                creatorRestrictedByOtherAlias,
                new System.Text.Json.JsonSerializerOptions(
                    System.Text.Json.JsonSerializerDefaults.Web
                )
            ),
        };

        dtDb.Jobs.AddRange(selectedExportJob, fullExportJob, creatorRedactedJob);
        await dtDb.SaveChangesAsync();

        user.SetPermissions([
            "datatransfer.jobs.view",
            "crm.opportunities.view",
            "crm.opportunities.export",
        ]);

        // 1. Caller restricted on FLS alias "targetCloseDate" MUST be blocked from downloading
        //    an artifact whose SelectedColumns explicitly contains canonical key "ExpectedCloseDate".
        restrictedFields.Clear();
        restrictedFields.Add("targetCloseDate");
        var aliasBypassAttempt = await orchestrator.DownloadArtifactAsync(
            selectedExportJob.Id,
            "export"
        );
        aliasBypassAttempt.IsFailure.Should().BeTrue();
        aliasBypassAttempt.Error!.Code.Should().Be("DataTransfer.Forbidden");

        // 2. When the creator ALSO had a different alias ("target_close_date") of the same column
        //    restricted, symmetric expansion proves the restricted column was excluded at export time.
        var symmetricCreatorRes = await orchestrator.DownloadArtifactAsync(
            creatorRedactedJob.Id,
            "export"
        );
        symmetricCreatorRes.IsSuccess.Should().BeTrue();
        await symmetricCreatorRes.Value.Content.DisposeAsync();

        // 3. Restricting only an alias ("import_secret_alias") of an ImportOnly column MUST NOT
        //    falsely block downloading an unrestricted full-column export artifact.
        restrictedFields.Clear();
        restrictedFields.Add("import_secret_alias");
        var importOnlyAliasRes = await orchestrator.DownloadArtifactAsync(
            fullExportJob.Id,
            "export"
        );
        importOnlyAliasRes.IsSuccess.Should().BeTrue();
        await importOnlyAliasRes.Value.Content.DisposeAsync();
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // SHARED TEST HARNESSES & HELPERS
    // ═══════════════════════════════════════════════════════════════════════════

    private static FieldEncryptionService CreateRealFieldEncryptionService()
    {
        var config = new ConfigurationBuilder().Build();
        var keyProvider = new LocalKeyManagementProvider(
            config,
            NullLogger<LocalKeyManagementProvider>.Instance
        );
        return new FieldEncryptionService(keyProvider, NullLogger<FieldEncryptionService>.Instance);
    }

    private static CustomFieldBatchDataExchangeBridge CreateRealCustomFieldBridge(
        CustomFieldsDbContext cfDb,
        ICurrentUser currentUser,
        IFieldEncryptionService fieldEncryption
    )
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));

        var registry = new ValueTypeHandlerRegistry(
            new IValueTypeHandler[]
            {
                new TextValueTypeHandler(localizer, NullLogger<TextValueTypeHandler>.Instance),
            }
        );

        return new CustomFieldBatchDataExchangeBridge(
            new CustomFieldRepository(cfDb),
            new CustomFieldValueRepository(cfDb),
            new CustomFieldRestrictionResolver(
                currentUser,
                NullLogger<CustomFieldRestrictionResolver>.Instance
            ),
            registry,
            new CustomFieldsUnitOfWork(cfDb),
            currentUser,
            NullLogger<CustomFieldBatchDataExchangeBridge>.Instance,
            fieldEncryption,
            new TenantEncryptionKeyRepository(cfDb)
        );
    }

    private static PostgreSqlCustomFieldsDbContext CreateCustomFieldsDb(
        Guid tenantId,
        ICurrentUser? currentUser = null
    ) =>
        new(
            new DbContextOptionsBuilder<PostgreSqlCustomFieldsDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            currentUser ?? new ConfigurableCurrentUser(tenantId)
        );

    private static PostgreSqlDataTransferDbContext CreateDataTransferDb(
        Guid tenantId,
        ICurrentUser currentUser
    ) =>
        new(
            new DbContextOptionsBuilder<PostgreSqlDataTransferDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            currentUser
        );

    private static PostgreSqlCRMDbContext CreateCrmDb(Guid tenantId, ICurrentUser currentUser) =>
        new(
            new DbContextOptionsBuilder<PostgreSqlCRMDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            currentUser
        );

    private static PostgreSqlContactsDbContext CreatePartyDb(
        Guid tenantId,
        ICurrentUser currentUser
    ) =>
        new(
            new DbContextOptionsBuilder<PostgreSqlContactsDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            currentUser
        );

    private static PostgreSqlIdentityDbContext CreateIdentityDb(
        Guid tenantId,
        ICurrentUser currentUser
    ) =>
        new(
            new DbContextOptionsBuilder<PostgreSqlIdentityDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            currentUser
        );

    private static void SeedDefaultPipeline(
        PostgreSqlCRMDbContext crmDb,
        Guid tenantId,
        out ICrmPipelineRepository pipelineRepo
    )
    {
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
        crmDb.SaveChanges();

        var sub = Substitute.For<ICrmPipelineRepository>();
        sub.GetDefaultPipelineAsync(Arg.Any<CancellationToken>()).Returns(pipeline);
        sub.EnsureDefaultPipelineAsync(Arg.Any<CancellationToken>()).Returns(pipeline);
        pipelineRepo = sub;
    }

    private static IRestrictedFieldsResolver CreateEmptyFls()
    {
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new HashSet<string>(StringComparer.OrdinalIgnoreCase)));
        return fls;
    }

    private static (
        DataExchangeOrchestrator Orchestrator,
        IFeatureChecker FeatureChecker,
        RecordingBlobStorage BlobStorage
    ) BuildOrchestrator(
        Guid tenantId,
        ICurrentUser currentUser,
        PostgreSqlDataTransferDbContext dtDb,
        IEnumerable<IEntityDataExchangeProvider> providers,
        IQuotaCounterService? quotaCounter = null,
        ICustomFieldBatchDataExchangeBridge? customFieldBridge = null,
        IDataTransferCancellationRegistry? cancellationRegistry = null,
        IEnumerable<EntityTypeItem>? registeredEntityTypes = null,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        featureChecker
            .GetLimitAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        var defaultQuota = quotaCounter ?? Substitute.For<IQuotaCounterService>();
        if (quotaCounter is null)
        {
            defaultQuota
                .GetQuotaStatusAsync(tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new QuotaStatusSnapshot(false, 0, 0, -1, -1));
            defaultQuota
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
        }

        var flsResolver = restrictedFieldsResolver ?? CreateEmptyFls();

        var entityTypeRegistry = Substitute.For<IEntityTypeRegistry>();
        entityTypeRegistry.IsRegistered(Arg.Any<string>()).Returns(false);
        if (registeredEntityTypes is not null)
        {
            foreach (var item in registeredEntityTypes)
            {
                entityTypeRegistry.IsRegistered(item.Key).Returns(true);
                entityTypeRegistry.Get(item.Key).Returns(item);
            }
        }

        var adminInfoResolver = Substitute.For<IAdminInfoResolver>();
        adminInfoResolver
            .IsActiveAdminAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var adminPermissionCache = Substitute.For<IAdminPermissionCache>();
        adminPermissionCache
            .GetPermissionsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(currentUser.Permissions, StringComparer.OrdinalIgnoreCase)
            );
        adminPermissionCache
            .GetIsSystemProtectedAdminAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(currentUser.IsSystemProtectedAdmin);

        var tenantInfoResolver = Substitute.For<ITenantInfoResolver>();
        tenantInfoResolver
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ci => new TenantBasicInfo(
                ci.ArgAt<Guid>(0),
                "Test Tenant",
                "TEST",
                IsActive: true,
                IsSuspended: false
            ));

        var accountRevocationCache = Substitute.For<IAccountRevocationCache>();
        accountRevocationCache
            .IsTokenRevokedAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(false);
        accountRevocationCache
            .IsJtiRevokedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var blobStorage = new RecordingBlobStorage();
        var orchestrator = new DataExchangeOrchestrator(
            dtDb,
            providers,
            new SpreadsheetStreamEngine(),
            blobStorage,
            currentUser,
            featureChecker,
            defaultQuota,
            flsResolver,
            customFieldBridge ?? new NoOpCustomFieldBatchDataExchangeBridge(),
            entityTypeRegistry,
            Substitute.For<IEntityLookupRegistry>(),
            Substitute.For<IAuditService>(),
            NullLogger<DataExchangeOrchestrator>.Instance,
            notificationService: null,
            wakeupSignal: null,
            cancellationRegistry: cancellationRegistry,
            adminInfoResolver: adminInfoResolver,
            adminPermissionCache: adminPermissionCache,
            tenantInfoResolver: tenantInfoResolver,
            accountRevocationCache: accountRevocationCache
        );

        return (orchestrator, featureChecker, blobStorage);
    }

    private static List<DataExchangeSheetMappingInputDto> BuildMappingsFromInspect(
        IReadOnlyList<DataExchangeInspectedSheetDto> sheets,
        DataExchangeImportMode mode
    ) =>
        sheets
            .Select(sheet => new DataExchangeSheetMappingInputDto(
                sheet.SheetName,
                sheet.SuggestedEntityKey!,
                mode,
                sheet
                    .SuggestedMappings.Where(m =>
                        !m.IsDiagnosticColumn && !string.IsNullOrWhiteSpace(m.TargetFieldKey)
                    )
                    .Select(m => new DataExchangeColumnMapping(
                        m.SourceColumnHeader,
                        m.TargetFieldKey!
                    ))
                    .ToList()
            ))
            .ToList();

    private static MemoryStream BuildSingleSheetXlsx(
        string sheetName,
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<string>> rows
    )
    {
        var ms = new MemoryStream();
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(sheetName);
        WriteSheetRows(ws, headers, rows);
        wb.SaveAs(ms);
        ms.Position = 0;
        return ms;
    }

    private static MemoryStream BuildPartyMultiSheetWorkbook(
        IReadOnlyList<IReadOnlyList<string>> orgRows,
        IReadOnlyList<IReadOnlyList<string>> personRows
    )
    {
        var ms = new MemoryStream();
        using var wb = new XLWorkbook();
        WriteSheetRows(wb.Worksheets.Add("Organizations"), ["LegalName", "Email"], orgRows);
        WriteSheetRows(wb.Worksheets.Add("People"), ["FullName", "Email"], personRows);
        wb.SaveAs(ms);
        ms.Position = 0;
        return ms;
    }

    private static MemoryStream BuildLeadAndOpportunityWorkbook(
        IReadOnlyList<IReadOnlyList<string>> leadRows,
        IReadOnlyList<IReadOnlyList<string>> oppRows
    )
    {
        var ms = new MemoryStream();
        using var wb = new XLWorkbook();
        WriteSheetRows(
            wb.Worksheets.Add("Leads"),
            ["Title", "Email", "CompanyName", "Status"],
            leadRows
        );
        WriteSheetRows(
            wb.Worksheets.Add("Opportunities"),
            ["Title", "DealKind", "EstimatedAmount", "CurrencyCode"],
            oppRows
        );
        wb.SaveAs(ms);
        ms.Position = 0;
        return ms;
    }

    private static MemoryStream BuildLargeLeadAndOpportunityWorkbook(int leadCount, int oppCount)
    {
        var leadRows = Enumerable
            .Range(1, leadCount)
            .Select(i =>
                (IReadOnlyList<string>)
                    [$"Queued Lead {i}", $"qlead{i}@club.test", $"Club {i}", "New"]
            )
            .ToList();
        var oppRows = Enumerable
            .Range(1, oppCount)
            .Select(i => (IReadOnlyList<string>)[$"Queued Opp {i}", "NewBusiness", "5000", "EGP"])
            .ToList();
        return BuildLeadAndOpportunityWorkbook(leadRows, oppRows);
    }

    private static void WriteSheetRows(
        IXLWorksheet ws,
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<string>> rows
    )
    {
        for (var c = 0; c < headers.Count; c++)
            ws.Cell(1, c + 1).Value = headers[c];

        for (var r = 0; r < rows.Count; r++)
        {
            for (var c = 0; c < rows[r].Count; c++)
                ws.Cell(r + 2, c + 1).Value = rows[r][c];
        }
    }

    // ─── In-Memory Atomic Quota Harness (Real QuotaCounterService) ───────────

    private sealed class InMemoryQuotaHarness : IAsyncDisposable
    {
        private readonly InMemoryAtomicQuotaRepository _repo = new();
        private readonly ServiceProvider _rootProvider;

        public QuotaCounterService Service { get; }

        public InMemoryQuotaHarness(Guid _)
        {
            var services = new ServiceCollection();
            services.AddScoped<IQuotaCounterRepository>(_ => _repo);
            _rootProvider = services.BuildServiceProvider();
            Service = new QuotaCounterService(
                _rootProvider,
                NullLogger<QuotaCounterService>.Instance
            );
        }

        public Task<QuotaCounter?> ReadCounterAsync(Guid tenantId, string resourceType) =>
            _repo.GetAsync(tenantId, resourceType);

        public Task<int> CountCountersAsync(Guid tenantId, string resourceType) =>
            _repo.CountAsync(tenantId, resourceType);

        public Task<List<QuotaReservationLease>> ReadLeasesAsync(
            Guid tenantId,
            string resourceType
        ) => _repo.ListLeasesAsync(tenantId, resourceType);

        public ValueTask DisposeAsync() => _rootProvider.DisposeAsync();
    }

    private sealed class InMemoryAtomicQuotaRepository : IQuotaCounterRepository
    {
        private readonly Lock _gate = new();
        private readonly Dictionary<(Guid TenantId, string ResourceType), QuotaCounter> _counters =
            new();
        private readonly Dictionary<Guid, QuotaReservationLease> _leases = new();

        public Task<QuotaCounter?> GetAsync(
            Guid tenantId,
            string resourceType,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                return Task.FromResult(
                    _counters.TryGetValue((tenantId, resourceType), out var c)
                        ? CloneCounter(c)
                        : null
                );
            }
        }

        public Task<int> CountAsync(Guid tenantId, string resourceType)
        {
            lock (_gate)
            {
                return Task.FromResult(_counters.ContainsKey((tenantId, resourceType)) ? 1 : 0);
            }
        }

        public Task<List<QuotaReservationLease>> ListLeasesAsync(Guid tenantId, string resourceType)
        {
            lock (_gate)
            {
                var list = _leases
                    .Values.Where(l =>
                        l.TenantId == tenantId
                        && string.Equals(l.ResourceType, resourceType, StringComparison.Ordinal)
                    )
                    .Select(CloneLease)
                    .ToList();
                return Task.FromResult(list);
            }
        }

        public Task<IReadOnlyList<QuotaCounter>> GetByTenantAsync(
            Guid tenantId,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                IReadOnlyList<QuotaCounter> list = _counters
                    .Values.Where(c => c.TenantId == tenantId)
                    .Select(CloneCounter)
                    .ToList();
                return Task.FromResult(list);
            }
        }

        public Task<int> GetPoolUsageAsync(
            Guid poolRootTenantId,
            string resourceType,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                var total = _counters
                    .Values.Where(c =>
                        c.PoolRootTenantId == poolRootTenantId
                        && string.Equals(c.ResourceType, resourceType, StringComparison.Ordinal)
                    )
                    .Sum(c => c.Used + c.Reserved);
                return Task.FromResult(total);
            }
        }

        public Task<bool> TryReserveSlotAsync(
            Guid tenantId,
            string resourceType,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                if (!_counters.TryGetValue((tenantId, resourceType), out var c))
                    return Task.FromResult(true);
                if (c.Max >= 0 && c.Max != int.MaxValue && c.Used + c.Reserved + 1 > c.Max)
                    return Task.FromResult(false);
                c.Reserved += 1;
                return Task.FromResult(true);
            }
        }

        public Task ConfirmReservationAsync(
            Guid tenantId,
            string resourceType,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                if (_counters.TryGetValue((tenantId, resourceType), out var c) && c.Reserved > 0)
                {
                    c.Reserved -= 1;
                    c.Used += 1;
                }
                return Task.CompletedTask;
            }
        }

        public Task ReleaseReservationAsync(
            Guid tenantId,
            string resourceType,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                if (_counters.TryGetValue((tenantId, resourceType), out var c) && c.Reserved > 0)
                    c.Reserved -= 1;
                return Task.CompletedTask;
            }
        }

        public Task IncrementUsedAsync(
            Guid tenantId,
            string resourceType,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                if (_counters.TryGetValue((tenantId, resourceType), out var c))
                    c.Used += 1;
                return Task.CompletedTask;
            }
        }

        public Task DecrementUsedAsync(
            Guid tenantId,
            string resourceType,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                if (_counters.TryGetValue((tenantId, resourceType), out var c) && c.Used > 0)
                    c.Used -= 1;
                return Task.CompletedTask;
            }
        }

        public Task<int> SetMaxForTenantAsync(
            Guid tenantId,
            int max,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                var updated = 0;
                foreach (var c in _counters.Values.Where(c => c.TenantId == tenantId))
                {
                    c.Max = max;
                    updated++;
                }
                return Task.FromResult(updated);
            }
        }

        public Task UpsertLimitsAsync(
            Guid tenantId,
            string resourceType,
            int max,
            Guid? poolRootTenantId,
            int poolMax,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                if (!_counters.TryGetValue((tenantId, resourceType), out var c))
                {
                    c = new QuotaCounter
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        ResourceType = resourceType,
                        Used = 0,
                        Reserved = 0,
                    };
                    _counters[(tenantId, resourceType)] = c;
                }
                c.Max = max;
                c.PoolRootTenantId = poolRootTenantId;
                c.PoolMax = poolMax;
                return Task.CompletedTask;
            }
        }

        public Task<int> ReconcileAsync(
            Guid tenantId,
            string resourceType,
            int used,
            int reserved,
            DateTime periodStartUtc,
            CancellationToken ct = default
        )
        {
            ArgumentOutOfRangeException.ThrowIfNegative(used);
            ArgumentOutOfRangeException.ThrowIfNegative(reserved);
            lock (_gate)
            {
                if (!_counters.TryGetValue((tenantId, resourceType), out var c))
                    return Task.FromResult(0);
                c.Used = used;
                c.Reserved = reserved;
                c.UsagePeriodStartUtc = periodStartUtc;
                return Task.FromResult(1);
            }
        }

        public Task<QuotaLeaseOutcome> TryReserveSlotsAsync(
            Guid tenantId,
            string resourceType,
            int count,
            TimeSpan ttl,
            string correlationKey,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                if (!_counters.TryGetValue((tenantId, resourceType), out var c))
                {
                    var lease = new QuotaReservationLease
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        ResourceType = resourceType,
                        ReservedCount = count,
                        ConfirmedCount = 0,
                        CorrelationKey = correlationKey,
                        Status = "Active",
                        ExpiresAtUtc = DateTime.UtcNow.Add(ttl),
                    };
                    _leases[lease.Id] = lease;
                    return Task.FromResult(
                        new QuotaLeaseOutcome(true, lease.Id, count, int.MaxValue, -1, null)
                    );
                }

                var isLimited = c.Max >= 0 && c.Max != int.MaxValue;
                if (isLimited && c.Used + c.Reserved + count > c.Max)
                {
                    var remaining = Math.Max(0, c.Max - c.Used - c.Reserved);
                    return Task.FromResult(
                        new QuotaLeaseOutcome(
                            false,
                            null,
                            0,
                            remaining,
                            c.Max,
                            $"Quota limit ({c.Max}) reached for {resourceType} (remaining {remaining}, requested {count})."
                        )
                    );
                }

                c.Reserved += count;
                var activeLease = new QuotaReservationLease
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ResourceType = resourceType,
                    ReservedCount = count,
                    ConfirmedCount = 0,
                    CorrelationKey = correlationKey,
                    Status = "Active",
                    ExpiresAtUtc = DateTime.UtcNow.Add(ttl),
                };
                _leases[activeLease.Id] = activeLease;
                var remainingAfter = isLimited
                    ? Math.Max(0, c.Max - c.Used - c.Reserved)
                    : int.MaxValue;
                return Task.FromResult(
                    new QuotaLeaseOutcome(true, activeLease.Id, count, remainingAfter, c.Max, null)
                );
            }
        }

        public Task ReconcileReservationLeaseAsync(
            Guid leaseId,
            int actualConfirmedCount,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                if (!_leases.TryGetValue(leaseId, out var lease) || lease.Status != "Active")
                    return Task.CompletedTask;

                var confirmed = Math.Max(0, actualConfirmedCount);
                lease.Status = "Reconciled";
                lease.ConfirmedCount = confirmed;
                lease.ReconciledAtUtc = DateTime.UtcNow;

                if (
                    lease.TenantId.HasValue
                    && _counters.TryGetValue((lease.TenantId.Value, lease.ResourceType), out var c)
                )
                {
                    c.Reserved = Math.Max(0, c.Reserved - lease.ReservedCount);
                    c.Used += confirmed;
                }
                return Task.CompletedTask;
            }
        }

        public Task<int> ReleaseExpiredReservationLeasesAsync(CancellationToken ct = default)
        {
            lock (_gate)
            {
                var now = DateTime.UtcNow;
                var released = 0;
                foreach (
                    var lease in _leases
                        .Values.Where(l => l.Status == "Active" && l.ExpiresAtUtc <= now)
                        .ToList()
                )
                {
                    lease.Status = "Expired";
                    lease.ReconciledAtUtc = now;
                    if (
                        lease.TenantId.HasValue
                        && _counters.TryGetValue(
                            (lease.TenantId.Value, lease.ResourceType),
                            out var c
                        )
                    )
                        c.Reserved = Math.Max(0, c.Reserved - lease.ReservedCount);
                    released++;
                }
                return Task.FromResult(released);
            }
        }

        public Task<QuotaCounterSnapshot> GetQuotaStatusAsync(
            Guid tenantId,
            string resourceType,
            CancellationToken ct = default
        )
        {
            lock (_gate)
            {
                if (!_counters.TryGetValue((tenantId, resourceType), out var c))
                    return Task.FromResult(new QuotaCounterSnapshot(false, 0, 0, -1, -1));

                var enforced = c.Max >= 0 && c.Max != int.MaxValue;
                var remaining = enforced ? Math.Max(0, c.Max - c.Used - c.Reserved) : -1;
                return Task.FromResult(
                    new QuotaCounterSnapshot(enforced, c.Used, c.Reserved, c.Max, remaining)
                );
            }
        }

        public Task EnsureCounterAsync(
            Guid tenantId,
            string resourceType,
            int maxLimit,
            int currentUsed,
            CancellationToken ct = default
        )
        {
            var normalizedUsed = Math.Max(0, currentUsed);
            lock (_gate)
            {
                if (!_counters.TryGetValue((tenantId, resourceType), out var c))
                {
                    _counters[(tenantId, resourceType)] = new QuotaCounter
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        ResourceType = resourceType,
                        Used = normalizedUsed,
                        Reserved = 0,
                        Max = maxLimit,
                        PoolMax = -1,
                    };
                    return Task.CompletedTask;
                }

                if (c.Max != maxLimit)
                    c.Max = maxLimit;
                if (c.Used == 0 && normalizedUsed > 0)
                    c.Used = normalizedUsed;
                return Task.CompletedTask;
            }
        }

        private static QuotaCounter CloneCounter(QuotaCounter c) =>
            new()
            {
                Id = c.Id,
                TenantId = c.TenantId,
                ResourceType = c.ResourceType,
                Used = c.Used,
                Reserved = c.Reserved,
                Max = c.Max,
                PoolRootTenantId = c.PoolRootTenantId,
                PoolMax = c.PoolMax,
                UsagePeriodStartUtc = c.UsagePeriodStartUtc,
            };

        private static QuotaReservationLease CloneLease(QuotaReservationLease l) =>
            new()
            {
                Id = l.Id,
                TenantId = l.TenantId,
                ResourceType = l.ResourceType,
                ReservedCount = l.ReservedCount,
                ConfirmedCount = l.ConfirmedCount,
                CorrelationKey = l.CorrelationKey,
                Status = l.Status,
                ExpiresAtUtc = l.ExpiresAtUtc,
                ReconciledAtUtc = l.ReconciledAtUtc,
            };
    }

    // ─── Test Doubles ───────────────────────────────────────────────────────

    private sealed class ConfigurableCurrentUser : ICurrentUser
    {
        private Guid? _tenantId;
        private bool _allPermissions = true;
        private readonly HashSet<string> _permissions = new(StringComparer.OrdinalIgnoreCase);

        public ConfigurableCurrentUser(Guid? tenantId, IEnumerable<string>? permissions = null)
        {
            _tenantId = tenantId;
            if (permissions is not null)
            {
                _allPermissions = false;
                foreach (var p in permissions)
                    _permissions.Add(p);
            }
        }

        public void SetTenant(Guid? tenantId) => _tenantId = tenantId;

        public void SetAllPermissions()
        {
            _allPermissions = true;
            _permissions.Clear();
        }

        public void SetPermissions(IEnumerable<string> permissions)
        {
            _allPermissions = false;
            _permissions.Clear();
            foreach (var p in permissions)
                _permissions.Add(p);
        }

        public Guid? Id { get; } = Guid.NewGuid();
        public string? Username => "sec-test-actor";
        public bool IsAuthenticated => true;
        public bool IsAdmin => _allPermissions;
        public bool IsSuperAdmin => false;
        public bool IsSystemProtectedAdmin => false;
        public Guid? TenantId => _tenantId;
        public Guid? ClaimTenantId => _tenantId;
        public string? TenantHierarchyPath => null;
        public bool IncludeChildTenants => false;
        public Guid? ContextTenantId => null;
        public Guid? EffectiveTenantId => _tenantId;
        private static readonly string[] AllTestPermissions =
        [
            "crm.leads.view",
            "crm.leads.import",
            "crm.leads.create",
            "crm.leads.update",
            "crm.leads.export",
            "crm.opportunities.view",
            "crm.opportunities.import",
            "crm.opportunities.create",
            "crm.opportunities.update",
            "crm.opportunities.export",
            "crm.accounts.view",
            "crm.accounts.import",
            "crm.accounts.create",
            "crm.accounts.update",
            "crm.accounts.export",
            "crm.contacts.view",
            "crm.contacts.import",
            "crm.contacts.create",
            "crm.contacts.update",
            "crm.contacts.export",
            "crm.activities.view",
            "crm.activities.import",
            "crm.activities.create",
            "crm.activities.update",
            "crm.activities.export",
            "test.view",
            "test.import",
            "test.create",
            "test.update",
            "test.export",
            "datatransfer.jobs.view",
            "datatransfer.jobs.manage",
            "datatransfer.migrations.execute",
            "datatransfer.presets.view",
            "datatransfer.presets.manage",
        ];

        public IEnumerable<string> Roles => _allPermissions ? ["Admin"] : [];
        public IEnumerable<string> Permissions =>
            _allPermissions ? AllTestPermissions : _permissions;
        public IReadOnlyDictionary<string, List<string>> RestrictedFields { get; } =
            new Dictionary<string, List<string>>();
        public IReadOnlyDictionary<string, string> PermissionScopes { get; } =
            new Dictionary<string, string>();
        public string? IpAddress => "127.0.0.1";
        public string? UserAgent => "EnterpriseSecurityTest";

        public bool HasPermission(string permission) =>
            _allPermissions || _permissions.Contains(permission);

        public bool HasPermissionForTenant(string permission, Guid? targetTenantId) =>
            _tenantId.HasValue && targetTenantId == _tenantId && HasPermission(permission);

        public bool CanAccessTenant(Guid? targetTenantId) =>
            _tenantId.HasValue && targetTenantId == _tenantId;

        public bool HasRole(string role) =>
            _allPermissions && role.Equals("Admin", StringComparison.OrdinalIgnoreCase);

        public string? GetClaim(string claimType) => null;
    }

    private sealed class RecordingBlobStorage : IBlobStorage
    {
        private readonly ConcurrentDictionary<(string Container, string FileName), byte[]> _store =
            new();
        public ConcurrentBag<string> RequestedKeys { get; } = new();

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
            RequestedKeys.Add(fileName);
            return _store.TryGetValue((container, fileName), out var bytes)
                ? Task.FromResult<Stream?>(new MemoryStream(bytes, writable: false))
                : Task.FromResult<Stream?>(null);
        }

        public Task<bool> DeleteAsync(
            string container,
            string fileName,
            CancellationToken ct = default
        ) => Task.FromResult(_store.TryRemove((container, fileName), out _));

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

    private sealed class TestCancellationRegistry : IDataTransferCancellationRegistry
    {
        private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _tokens = new();

        public CancellationToken RegisterJob(Guid jobId, CancellationToken hostToken)
        {
            var linked = CancellationTokenSource.CreateLinkedTokenSource(hostToken);
            _tokens[jobId] = linked;
            return linked.Token;
        }

        public bool RequestCancel(Guid jobId)
        {
            if (_tokens.TryGetValue(jobId, out var cts))
            {
                cts.Cancel();
                return true;
            }
            return false;
        }

        public void UnregisterJob(Guid jobId)
        {
            if (_tokens.TryRemove(jobId, out var cts))
                cts.Dispose();
        }
    }

    private sealed class CancellingOnFirstChunkProvider(
        IEntityDataExchangeProvider inner,
        Action triggerCancel
    ) : IEntityDataExchangeProvider
    {
        private bool _triggered;
        public string EntityKey => inner.EntityKey;

        public ValueTask<DataExchangeEntityDescriptor> GetDescriptorAsync(
            Guid tenantId,
            CancellationToken ct = default
        ) => inner.GetDescriptorAsync(tenantId, ct);

        public ValueTask<IReadOnlyList<DataExchangeRowValidationError>> ValidateRowAsync(
            DataExchangeRowPayload row,
            DataExchangeExecutionContext context
        ) => inner.ValidateRowAsync(row, context);

        public ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
            IReadOnlyList<DataExchangeRowPayload> rows,
            DataExchangeExecutionContext context
        )
        {
            if (!_triggered)
            {
                _triggered = true;
                triggerCancel();
                context.CancellationToken.ThrowIfCancellationRequested();
            }
            return inner.ExecuteChunkAsync(rows, context);
        }

        public IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ExportRowsAsync(
            DataExchangeExportQuery query,
            CancellationToken ct = default
        ) => inner.ExportRowsAsync(query, ct);
    }

    private sealed class TestArtifactProvider : IEntityDataExchangeProvider
    {
        public string EntityKey => "test.player";

        public ValueTask<DataExchangeEntityDescriptor> GetDescriptorAsync(
            Guid tenantId,
            CancellationToken ct = default
        ) =>
            ValueTask.FromResult(
                new DataExchangeEntityDescriptor(
                    EntityKey: EntityKey,
                    OwningModule: "Test",
                    DisplayNameEn: "Player",
                    DisplayNameAr: "لاعب",
                    DescriptionEn: "Test player",
                    DescriptionAr: "لاعب اختبار",
                    RequiredFeatureKey: "TestModule.Enabled",
                    ModuleImportFeatureKey: "TestModule.BulkImport",
                    RequiredImportPermission: "test.import",
                    RequiredExportPermission: "test.export",
                    RequiredCreatePermission: "test.create",
                    RequiredUpdatePermission: "test.update",
                    RequiredViewPermission: "test.view",
                    QuotaResourceType: null,
                    SupportsBulkAutoCreateLookup: false,
                    SupportsIdentityOnboardingModes: false,
                    SupportedModes: [DataExchangeImportMode.Insert],
                    ParentEntityKeys: [],
                    Columns:
                    [
                        new DataExchangeColumnDescriptor(
                            "FullName",
                            "Full Name",
                            "الاسم",
                            DataExchangeColumnType.String
                        ),
                    ]
                )
            );

        public ValueTask<IReadOnlyList<DataExchangeRowValidationError>> ValidateRowAsync(
            DataExchangeRowPayload row,
            DataExchangeExecutionContext context
        ) => ValueTask.FromResult<IReadOnlyList<DataExchangeRowValidationError>>([]);

        public ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
            IReadOnlyList<DataExchangeRowPayload> rows,
            DataExchangeExecutionContext context
        ) => ValueTask.FromResult(new DataExchangeChunkResult([], 0));

        public async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ExportRowsAsync(
            DataExchangeExportQuery query,
            [EnumeratorCancellation] CancellationToken ct = default
        )
        {
            await Task.CompletedTask;
            yield break;
        }
    }

    private sealed class AliasedFlsArtifactProvider : IEntityDataExchangeProvider
    {
        public const string Key = "crm.opportunity";
        public string EntityKey => Key;

        public ValueTask<DataExchangeEntityDescriptor> GetDescriptorAsync(
            Guid tenantId,
            CancellationToken ct = default
        ) =>
            ValueTask.FromResult(
                new DataExchangeEntityDescriptor(
                    EntityKey: Key,
                    OwningModule: "CRM",
                    DisplayNameEn: "Opportunity",
                    DisplayNameAr: "فرصة",
                    DescriptionEn: "CRM Opportunity",
                    DescriptionAr: "فرصة",
                    RequiredFeatureKey: "CRM.Enabled",
                    ModuleImportFeatureKey: "CRM.BulkImport",
                    RequiredImportPermission: "crm.opportunities.import",
                    RequiredExportPermission: "crm.opportunities.export",
                    RequiredCreatePermission: "crm.opportunities.create",
                    RequiredUpdatePermission: "crm.opportunities.update",
                    RequiredViewPermission: "crm.opportunities.view",
                    QuotaResourceType: null,
                    SupportsBulkAutoCreateLookup: false,
                    SupportsIdentityOnboardingModes: false,
                    SupportedModes: [DataExchangeImportMode.Insert],
                    ParentEntityKeys: [],
                    Columns:
                    [
                        new DataExchangeColumnDescriptor(
                            "ExpectedCloseDate",
                            "Expected Close Date",
                            "تاريخ الإغلاق المتوقع",
                            DataExchangeColumnType.Date,
                            Direction: DataExchangeFieldDirection.Both,
                            Aliases: ["targetCloseDate", "target_close_date", "close_date"]
                        ),
                        new DataExchangeColumnDescriptor(
                            "ImportSecret",
                            "Import Secret",
                            "سر الاستيراد",
                            DataExchangeColumnType.String,
                            Direction: DataExchangeFieldDirection.ImportOnly,
                            Aliases: ["import_secret_alias"]
                        ),
                    ]
                )
            );

        public ValueTask<IReadOnlyList<DataExchangeRowValidationError>> ValidateRowAsync(
            DataExchangeRowPayload row,
            DataExchangeExecutionContext context
        ) => ValueTask.FromResult<IReadOnlyList<DataExchangeRowValidationError>>([]);

        public ValueTask<DataExchangeChunkResult> ExecuteChunkAsync(
            IReadOnlyList<DataExchangeRowPayload> rows,
            DataExchangeExecutionContext context
        ) => ValueTask.FromResult(new DataExchangeChunkResult([], 0));

        public async IAsyncEnumerable<IReadOnlyDictionary<string, string?>> ExportRowsAsync(
            DataExchangeExportQuery query,
            [EnumeratorCancellation] CancellationToken ct = default
        )
        {
            await Task.CompletedTask;
            yield break;
        }
    }
}
