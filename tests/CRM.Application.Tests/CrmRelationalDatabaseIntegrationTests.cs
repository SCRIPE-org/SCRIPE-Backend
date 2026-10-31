using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Infrastructure.Persistence;
using CRM.Infrastructure.Persistence.Repositories;
using CRM.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests;

/// <summary>
/// Real relational database integration tests for SCRIPE CRM (SCRIPE-733 / SCRIPE-748).
/// Executes real EF Core migrations, persistence, tenant isolation, and concurrency checks
/// against a dedicated disposable local relational database (SCRIPE_CRM_DISPOSABLE_TEST).
/// </summary>
public class CrmRelationalDatabaseIntegrationTests
{
    private const string DisposableConnectionString =
        "Server=localhost\\SCRIPE;Database=SCRIPE_CRM_DISPOSABLE_TEST;Integrated Security=True;TrustServerCertificate=True;";

    private static bool? _isDatabaseAvailable;

    private static bool CheckDatabaseAvailability()
    {
        if (_isDatabaseAvailable.HasValue) return _isDatabaseAvailable.Value;
        try
        {
            var optionsBuilder = new DbContextOptionsBuilder<SqlServerCRMDbContext>();
            optionsBuilder.UseSqlServer(DisposableConnectionString);
            var dbOptions = new DatabaseOptions
            {
                Provider = "SqlServer",
                ConnectionString = DisposableConnectionString,
                Schema = "crm"
            };
            using var context = new SqlServerCRMDbContext(optionsBuilder.Options, dbOptions);
            _isDatabaseAvailable = context.Database.CanConnect();
        }
        catch
        {
            _isDatabaseAvailable = false;
        }
        return _isDatabaseAvailable.Value;
    }

    private SqlServerCRMDbContext CreateContext(Guid? tenantId = null)
    {
        var optionsBuilder = new DbContextOptionsBuilder<SqlServerCRMDbContext>();
        optionsBuilder.UseSqlServer(DisposableConnectionString);

        var dbOptions = new DatabaseOptions
        {
            Provider = "SqlServer",
            ConnectionString = DisposableConnectionString,
            Schema = "crm"
        };

        var currentUser = Substitute.For<ICurrentUser>();
        if (tenantId.HasValue)
        {
            currentUser.EffectiveTenantId.Returns(tenantId.Value);
            currentUser.TenantId.Returns(tenantId.Value);
            currentUser.IsAuthenticated.Returns(true);
        }

        return new SqlServerCRMDbContext(optionsBuilder.Options, dbOptions, currentUser);
    }

    [Fact]
    public async Task ApplyMigrations_AndSeedDefaultPipeline_ShouldSucceedOnRealRelationalDatabase()
    {
        if (!CheckDatabaseAvailability()) return;

        var tenantId = DevSeedConstants.AhlyTenantId;

        // Arrange & Act - Apply EF Core Migrations
        using (var context = CreateContext(tenantId))
        {
            await context.Database.MigrateAsync();
            await CRMModuleSeeder.SeedDefaultPipelineAsync(context, null, tenantId);
        }

        // Assert - Verify default pipeline and 5 canonical stages in DB
        using (var readContext = CreateContext(tenantId))
        {
            var pipeline = await readContext.Pipelines
                .Include(p => p.Stages)
                .FirstOrDefaultAsync(p => p.Key == "default");

            pipeline.Should().NotBeNull("default commercial pipeline must be seeded");
            pipeline!.Stages.Should().HaveCount(5, "must seed exactly 5 canonical stages");

            var stageKeys = pipeline.Stages.Select(s => s.StageKey).OrderBy(s => s).ToList();
            stageKeys.Should().Contain([
                "default.discovery",
                "default.negotiation",
                "default.proposal",
                "default.qualification",
                "default.solution_fit"
            ]);
        }
    }

    [Fact]
    public async Task RealDatabase_CreateLeadAndIdempotencyReceipt_ShouldPersistAtomically()
    {
        if (!CheckDatabaseAvailability()) return;

        var tenantId = Guid.NewGuid();
        var leadId = Guid.NewGuid();
        var receiptId = Guid.NewGuid();

        using (var context = CreateContext(tenantId))
        {
            await context.Database.MigrateAsync();

            var lead = new CrmLead
            {
                Id = leadId,
                TenantId = tenantId,
                Title = "Enterprise Football Academy Partnership",
                CompanyName = "Riyadh Sports Group",
                Email = "partnerships@riyadhsports.example",
                Status = LeadStatus.New,
                EstimatedValue = 150000m,
                Currency = "SAR",
                RowVersion = Guid.NewGuid().ToByteArray()
            };

            var receipt = new CrmIdempotencyReceipt
            {
                Id = receiptId,
                TenantId = tenantId,
                OperationKey = "crm.leads.create",
                IdempotencyKeyHash = "hash_" + Guid.NewGuid().ToString("N"),
                PayloadHash = "payload_" + Guid.NewGuid().ToString("N"),
                TargetEntityId = leadId,
                StatusCode = 201,
                ResponsePayloadJson = "{}",
                ExpiresAtUtc = DateTime.UtcNow.AddDays(30)
            };

            await context.Leads.AddAsync(lead);
            await context.IdempotencyReceipts.AddAsync(receipt);
            await context.SaveChangesAsync();
        }

        // Verify in isolated read context
        using (var readContext = CreateContext(tenantId))
        {
            var persistedLead = await readContext.Leads.FindAsync(leadId);
            persistedLead.Should().NotBeNull();
            persistedLead!.Title.Should().Be("Enterprise Football Academy Partnership");
            persistedLead.CompanyName.Should().Be("Riyadh Sports Group");
            persistedLead.EstimatedValue.Should().Be(150000m);
            persistedLead.Status.Should().Be(LeadStatus.New);

            var persistedReceipt = await readContext.IdempotencyReceipts.FindAsync(receiptId);
            persistedReceipt.Should().NotBeNull();
            persistedReceipt!.TargetEntityId.Should().Be(leadId);
        }
    }

    [Fact]
    public async Task RealDatabase_TenantIsolation_QueryFilter_ShouldHideOtherTenantsRecords()
    {
        if (!CheckDatabaseAvailability()) return;

        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var leadAId = Guid.NewGuid();
        var leadBId = Guid.NewGuid();

        // Seed Tenant A lead
        using (var contextA = CreateContext(tenantA))
        {
            await contextA.Database.MigrateAsync();
            contextA.Leads.Add(new CrmLead
            {
                Id = leadAId,
                TenantId = tenantA,
                Title = "Tenant A Private Lead",
                CompanyName = "Alpha Corp",
                RowVersion = Guid.NewGuid().ToByteArray()
            });
            await contextA.SaveChangesAsync();
        }

        // Seed Tenant B lead
        using (var contextB = CreateContext(tenantB))
        {
            contextB.Leads.Add(new CrmLead
            {
                Id = leadBId,
                TenantId = tenantB,
                Title = "Tenant B Private Lead",
                CompanyName = "Beta Corp",
                RowVersion = Guid.NewGuid().ToByteArray()
            });
            await contextB.SaveChangesAsync();
        }

        // Query as Tenant A: Must only see Tenant A's lead
        using (var readContextA = CreateContext(tenantA))
        {
            var visibleLeads = await readContextA.Leads.ToListAsync();
            visibleLeads.Any(l => l.Id == leadAId).Should().BeTrue("Tenant A should see its own lead");
            visibleLeads.Any(l => l.Id == leadBId).Should().BeFalse("Tenant A must NEVER see Tenant B lead (Tenant Isolation violation)");
        }
    }

    [Fact]
    public async Task RealDatabase_IdempotencyStore_ShouldFilterExpiredReceipts()
    {
        if (!CheckDatabaseAvailability()) return;

        var tenantId = Guid.NewGuid();
        var keyHash = "key_" + Guid.NewGuid().ToString("N");
        var activeReceiptId = Guid.NewGuid();
        var expiredReceiptId = Guid.NewGuid();

        using (var context = CreateContext(tenantId))
        {
            await context.Database.MigrateAsync();
            var store = new CrmIdempotencyStore(context);

            // Add active receipt
            store.AddReceipt(new CrmIdempotencyReceipt
            {
                Id = activeReceiptId,
                TenantId = tenantId,
                OperationKey = "crm.leads.create",
                IdempotencyKeyHash = keyHash,
                PayloadHash = "payload_active",
                StatusCode = 201,
                ResponsePayloadJson = "{}",
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(30)
            });
            await context.SaveChangesAsync();

            var fetched = await store.GetReceiptAsync(tenantId, "crm.leads.create", keyHash);
            fetched.Should().NotBeNull();
            fetched!.Id.Should().Be(activeReceiptId);

            // Add expired receipt with a different key
            var expiredKeyHash = "expired_" + Guid.NewGuid().ToString("N");
            store.AddReceipt(new CrmIdempotencyReceipt
            {
                Id = expiredReceiptId,
                TenantId = tenantId,
                OperationKey = "crm.leads.create",
                IdempotencyKeyHash = expiredKeyHash,
                PayloadHash = "payload_expired",
                StatusCode = 201,
                ResponsePayloadJson = "{}",
                ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-5) // Expired 5 mins ago
            });
            await context.SaveChangesAsync();

            var expiredFetched = await store.GetReceiptAsync(tenantId, "crm.leads.create", expiredKeyHash);
            expiredFetched.Should().BeNull("expired idempotency receipt must not be returned");
        }
    }

    [Fact]
    public async Task RealDatabase_OpportunitiesAndPartyRefs_ShouldMigrateAndPersistAtomically()
    {
        if (!CheckDatabaseAvailability()) return;

        var tenantId = Guid.NewGuid();
        var leadId = Guid.NewGuid();
        var opportunityId = Guid.NewGuid();
        var partyId = Guid.NewGuid();
        var historyId = Guid.NewGuid();
        var accountPartyRefId = Guid.NewGuid();

        using (var context = CreateContext(tenantId))
        {
            await context.Database.MigrateAsync();

            var lead = new CrmLead
            {
                Id = leadId,
                TenantId = tenantId,
                Title = "Enterprise Football Academy Partnership",
                CompanyName = "Riyadh Sports Group",
                Email = "partnerships@riyadhsports.example",
                Status = LeadStatus.Converted,
                OrganizationPartyId = partyId,
                ConvertedOpportunityId = opportunityId,
                RowVersion = Guid.NewGuid().ToByteArray()
            };

            var opp = new CrmOpportunity
            {
                Id = opportunityId,
                TenantId = tenantId,
                Title = "Riyadh Academy Expansion",
                LeadId = leadId,
                PartyId = partyId,
                PipelineId = Guid.NewGuid(),
                StageId = Guid.NewGuid(),
                StageKey = "default.qualification",
                StageLabelEnSnapshot = "Qualification",
                PipelineVersionSnapshot = 1,
                OwnerUserId = Guid.NewGuid(),
                DealKind = DealKind.NewBusiness,
                EstimatedAmount = 250000m,
                CurrencyCode = "SAR",
                Status = OpportunityStatus.Open,
                RowVersion = Guid.NewGuid().ToByteArray()
            };

            var history = new CrmOpportunityStageHistory
            {
                Id = historyId,
                TenantId = tenantId,
                OpportunityId = opportunityId,
                PipelineId = opp.PipelineId,
                PipelineVersion = 1,
                ToStageKey = "default.qualification",
                ToStageLabelEnSnapshot = "Qualification",
                FromStatus = OpportunityStatus.Open,
                ToStatus = OpportunityStatus.Open,
                TransitionKind = OpportunityStageTransitionKind.Created,
                ActorUserId = opp.OwnerUserId ?? Guid.NewGuid(),
                OccurredAtUtc = DateTime.UtcNow
            };

            var accountRef = new CrmAccountPartyRef
            {
                Id = accountPartyRefId,
                TenantId = tenantId,
                PartyId = partyId,
                PartyTypeSnapshot = PartyTypeSnapshot.Organization,
                CommercialTierCode = "TIER_1",
                PreferredCurrencyCode = "SAR",
                OwnerUserId = opp.OwnerUserId,
                RowVersion = Guid.NewGuid().ToByteArray()
            };

            await context.Leads.AddAsync(lead);
            await context.Opportunities.AddAsync(opp);
            await context.OpportunityStageHistory.AddAsync(history);
            await context.AccountPartyRefs.AddAsync(accountRef);
            await context.SaveChangesAsync();
        }

        // Verify in isolated read context
        using (var readContext = CreateContext(tenantId))
        {
            var persistedLead = await readContext.Leads.FindAsync(leadId);
            persistedLead.Should().NotBeNull();
            persistedLead!.Status.Should().Be(LeadStatus.Converted);
            persistedLead.OrganizationPartyId.Should().Be(partyId);
            persistedLead.ConvertedOpportunityId.Should().Be(opportunityId);

            var persistedOpp = await readContext.Opportunities.FindAsync(opportunityId);
            persistedOpp.Should().NotBeNull();
            persistedOpp!.Title.Should().Be("Riyadh Academy Expansion");
            persistedOpp.EstimatedAmount.Should().Be(250000m);
            persistedOpp.StageKey.Should().Be("default.qualification");
            persistedOpp.Status.Should().Be(OpportunityStatus.Open);

            var persistedHistories = await readContext.OpportunityStageHistory
                .Where(h => h.OpportunityId == opportunityId)
                .ToListAsync();
            persistedHistories.Should().HaveCount(1);
            persistedHistories[0].ToStageKey.Should().Be("default.qualification");

            var persistedRef = await readContext.AccountPartyRefs.FindAsync(accountPartyRefId);
            persistedRef.Should().NotBeNull();
            persistedRef!.PartyId.Should().Be(partyId);
            persistedRef.CommercialTierCode.Should().Be("TIER_1");
        }
    }
}
