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

    [Fact]
    public async Task RealDatabase_CompleteLifecycle_LeadIntake_Qualify_LinkParty_ConvertToOpportunity_AndConcurrency()
    {
        if (!CheckDatabaseAvailability()) return;

        var tenantId = Guid.NewGuid();
        var leadId = Guid.NewGuid();
        var orgPartyId = Guid.NewGuid();
        var personPartyId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var oppId = Guid.NewGuid();
        var initialRowVersion = Guid.NewGuid().ToByteArray();

        // Step 1: Create Lead with Status = New
        using (var context = CreateContext(tenantId))
        {
            await context.Database.MigrateAsync();

            var lead = new CrmLead
            {
                Id = leadId,
                TenantId = tenantId,
                Title = "Elite Academy Expansion Agreement",
                CompanyName = "Jeddah Athletic FC",
                FirstName = "Sami",
                LastName = "Al-Jaber",
                Email = "sami@jeddahathletic.example",
                Status = LeadStatus.New,
                EstimatedValue = 500000m,
                Currency = "SAR",
                RowVersion = initialRowVersion
            };

            await context.Leads.AddAsync(lead);
            await context.SaveChangesAsync();
        }

        // Step 2: Qualify Lead
        byte[] qualifiedRowVersion;
        using (var context = CreateContext(tenantId))
        {
            var lead = await context.Leads.FindAsync(leadId);
            lead.Should().NotBeNull();
            lead!.Status.Should().Be(LeadStatus.New);

            lead.Qualify(notes: "Commercial fit confirmed with club board");
            qualifiedRowVersion = Guid.NewGuid().ToByteArray();
            lead.RowVersion = qualifiedRowVersion;

            await context.SaveChangesAsync();
        }

        // Step 3: Link Organization and Person Parties
        byte[] linkedRowVersion;
        using (var context = CreateContext(tenantId))
        {
            var lead = await context.Leads.FindAsync(leadId);
            lead.Should().NotBeNull();
            lead!.Status.Should().Be(LeadStatus.Qualified);
            lead.QualificationDecision.Should().Be(QualificationDecision.Qualified);

            lead.LinkParty(orgPartyId, personPartyId, accountId);
            linkedRowVersion = Guid.NewGuid().ToByteArray();
            lead.RowVersion = linkedRowVersion;

            await context.SaveChangesAsync();
        }

        // Step 4: Convert Lead to Opportunity and persist Opportunity + StageHistory
        using (var context = CreateContext(tenantId))
        {
            var lead = await context.Leads.FindAsync(leadId);
            lead.Should().NotBeNull();
            lead!.OrganizationPartyId.Should().Be(orgPartyId);
            lead.PersonPartyId.Should().Be(personPartyId);
            lead.AccountId.Should().Be(accountId);

            lead.Convert(oppId, accountId, personPartyId);
            lead.RowVersion = Guid.NewGuid().ToByteArray();

            var opp = new CrmOpportunity
            {
                Id = oppId,
                TenantId = tenantId,
                Title = lead.Title ?? "Elite Academy Expansion Agreement",
                LeadId = leadId,
                PartyId = orgPartyId,
                PipelineId = Guid.NewGuid(),
                StageId = Guid.NewGuid(),
                StageKey = "default.qualification",
                StageLabelEnSnapshot = "Qualification",
                PipelineVersionSnapshot = 1,
                OwnerUserId = Guid.NewGuid(),
                DealKind = DealKind.Expansion,
                EstimatedAmount = lead.EstimatedValue ?? 500000m,
                CurrencyCode = "SAR",
                Status = OpportunityStatus.Open,
                RowVersion = Guid.NewGuid().ToByteArray()
            };

            var history = new CrmOpportunityStageHistory
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                OpportunityId = oppId,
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

            await context.Opportunities.AddAsync(opp);
            await context.OpportunityStageHistory.AddAsync(history);
            await context.SaveChangesAsync();
        }

        // Step 5: In fresh isolated DbContext, verify all relationships
        using (var readContext = CreateContext(tenantId))
        {
            var convertedLead = await readContext.Leads.FindAsync(leadId);
            convertedLead.Should().NotBeNull();
            convertedLead!.Status.Should().Be(LeadStatus.Converted);
            convertedLead.QualificationDecision.Should().Be(QualificationDecision.Qualified);
            convertedLead.OrganizationPartyId.Should().Be(orgPartyId);
            convertedLead.PersonPartyId.Should().Be(personPartyId);
            convertedLead.AccountId.Should().Be(accountId);
            convertedLead.ConvertedAccountId.Should().Be(accountId);
            convertedLead.ConvertedOpportunityId.Should().Be(oppId);

            var createdOpp = await readContext.Opportunities.FindAsync(oppId);
            createdOpp.Should().NotBeNull();
            createdOpp!.LeadId.Should().Be(leadId);
            createdOpp.PartyId.Should().Be(orgPartyId);
            createdOpp.DealKind.Should().Be(DealKind.Expansion);
            createdOpp.StageKey.Should().Be("default.qualification");
            createdOpp.Status.Should().Be(OpportunityStatus.Open);

            var histories = await readContext.OpportunityStageHistory
                .Where(h => h.OpportunityId == oppId)
                .ToListAsync();
            histories.Should().HaveCount(1);
            histories[0].ToStageKey.Should().Be("default.qualification");
            histories[0].TransitionKind.Should().Be(OpportunityStageTransitionKind.Created);

            // Step 6: Verify duplicate conversion attempt and post-conversion party linking fail on terminal state
            var duplicateAction = () => convertedLead.Convert(Guid.NewGuid());
            duplicateAction.Should().Throw<InvalidOperationException>()
                .WithMessage("*terminal*");

            var terminalLinkAction = () => convertedLead.LinkParty(Guid.NewGuid(), null);
            terminalLinkAction.Should().Throw<InvalidOperationException>()
                .WithMessage("*terminal*");
        }

        // Step 7: Verify optimistic concurrency conflict on stale RowVersion
        using (var contextStale = CreateContext(tenantId))
        {
            var staleLead = await contextStale.Leads.FindAsync(leadId);
            staleLead.Should().NotBeNull();

            // Set original concurrency token to the initial row version (stale)
            contextStale.Entry(staleLead!).Property(e => e.RowVersion).OriginalValue = initialRowVersion;
            staleLead!.Notes = "Concurrent conflicting update attempt";

            var act = async () => await contextStale.SaveChangesAsync();
            await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
        }
    }

    [Fact]
    public async Task RealDatabase_PartyOperationCorrelation_PartyRefs_AndRetryRecovery_ShouldPersistAtomically()
    {
        if (!CheckDatabaseAvailability()) return;

        var tenantId = Guid.NewGuid();
        var leadId = Guid.NewGuid();
        var orgPartyId = Guid.NewGuid();
        var personPartyId = Guid.NewGuid();
        var accountRefId = Guid.NewGuid();
        var contactRefId = Guid.NewGuid();
        var initialRowVersion = Guid.NewGuid().ToByteArray();
        var idempotencyKeyHash = "hash_" + Guid.NewGuid().ToString("N");
        var payloadHash = "payload_" + Guid.NewGuid().ToString("N");

        // Step 1: Ensure migrations and insert initial Lead
        using (var context = CreateContext(tenantId))
        {
            await context.Database.MigrateAsync();

            var lead = new CrmLead
            {
                Id = leadId,
                TenantId = tenantId,
                Title = "Enterprise Football Operations Expansion",
                CompanyName = "Al-Nassr Sports Club",
                FirstName = "Majed",
                LastName = "Abdullah",
                Email = "majed@alnassr.example",
                Status = LeadStatus.Working,
                EstimatedValue = 750000m,
                Currency = "SAR",
                RowVersion = initialRowVersion
            };

            await context.Leads.AddAsync(lead);
            await context.SaveChangesAsync();
        }

        // Step 2: Simulate attempt 1 failure in a transaction (simulating partial external facade success, DB rollback)
        using (var contextAttempt1 = CreateContext(tenantId))
        {
            using var tx = await contextAttempt1.Database.BeginTransactionAsync();
            var lead = await contextAttempt1.Leads.FindAsync(leadId);
            lead.Should().NotBeNull();

            // Link party in memory
            lead!.LinkParty(orgPartyId, personPartyId, accountRefId);

            // Add party refs and correlation
            var accountRef = new CrmAccountPartyRef
            {
                Id = accountRefId,
                TenantId = tenantId,
                PartyId = orgPartyId,
                PartyTypeSnapshot = PartyTypeSnapshot.Organization,
                OwnerUserId = Guid.NewGuid()
            };
            var contactRef = new CrmContactPartyRef
            {
                Id = contactRefId,
                TenantId = tenantId,
                PersonPartyId = personPartyId,
                PrimaryAccountId = accountRefId,
                OwnerUserId = Guid.NewGuid()
            };
            var correlation = new CrmPartyOperationCorrelation
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                CrmEntityType = "crm.lead",
                CrmEntityId = leadId,
                PartyId = orgPartyId,
                CorrelationKind = "OrganizationPartyLink",
                CorrelatedAtUtc = DateTime.UtcNow
            };

            await contextAttempt1.AccountPartyRefs.AddAsync(accountRef);
            await contextAttempt1.ContactPartyRefs.AddAsync(contactRef);
            await contextAttempt1.PartyCorrelations.AddAsync(correlation);
            await contextAttempt1.SaveChangesAsync();

            // Simulate failure before committing transaction (transient crash / timeout)
            await tx.RollbackAsync();
        }

        // Verify that attempt 1 failure resulted in 0 persisted refs, correlations, or idempotency receipts
        using (var verifyContext = CreateContext(tenantId))
        {
            var unlinkedLead = await verifyContext.Leads.FindAsync(leadId);
            unlinkedLead.Should().NotBeNull();
            unlinkedLead!.OrganizationPartyId.Should().BeNull();
            unlinkedLead.PersonPartyId.Should().BeNull();

            var anyAccountRef = await verifyContext.AccountPartyRefs.AnyAsync(a => a.Id == accountRefId);
            anyAccountRef.Should().BeFalse();

            var anyContactRef = await verifyContext.ContactPartyRefs.AnyAsync(c => c.Id == contactRefId);
            anyContactRef.Should().BeFalse();

            var anyCorrelation = await verifyContext.PartyCorrelations.AnyAsync(c => c.CrmEntityId == leadId);
            anyCorrelation.Should().BeFalse();

            var anyReceipt = await verifyContext.IdempotencyReceipts.AnyAsync(r => r.IdempotencyKeyHash == idempotencyKeyHash);
            anyReceipt.Should().BeFalse();
        }

        // Step 3: Attempt 2 (Retry recovery with same Idempotency-Key and recovered party IDs)
        using (var contextAttempt2 = CreateContext(tenantId))
        {
            var lead = await contextAttempt2.Leads.FindAsync(leadId);
            lead.Should().NotBeNull();

            // Apply party linking with the same party IDs
            lead!.LinkParty(orgPartyId, personPartyId, accountRefId);
            lead.RowVersion = Guid.NewGuid().ToByteArray();

            var accountRef = new CrmAccountPartyRef
            {
                Id = accountRefId,
                TenantId = tenantId,
                PartyId = orgPartyId,
                PartyTypeSnapshot = PartyTypeSnapshot.Organization,
                OwnerUserId = Guid.NewGuid()
            };

            var contactRef = new CrmContactPartyRef
            {
                Id = contactRefId,
                TenantId = tenantId,
                PersonPartyId = personPartyId,
                PrimaryAccountId = accountRefId,
                OwnerUserId = Guid.NewGuid()
            };

            var orgCorrelation = new CrmPartyOperationCorrelation
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                CrmEntityType = "crm.lead",
                CrmEntityId = leadId,
                PartyId = orgPartyId,
                CorrelationKind = "OrganizationPartyLink",
                CorrelatedAtUtc = DateTime.UtcNow
            };

            var personCorrelation = new CrmPartyOperationCorrelation
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                CrmEntityType = "crm.lead",
                CrmEntityId = leadId,
                PartyId = personPartyId,
                CorrelationKind = "PersonPartyLink",
                CorrelatedAtUtc = DateTime.UtcNow
            };

            var receipt = new CrmIdempotencyReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                OperationKey = "crm.leads.link-party",
                IdempotencyKeyHash = idempotencyKeyHash,
                PayloadHash = payloadHash,
                TargetEntityId = leadId,
                StatusCode = 200,
                ResponsePayloadJson = "{}",
                ExpiresAtUtc = DateTime.UtcNow.AddDays(30)
            };

            await contextAttempt2.AccountPartyRefs.AddAsync(accountRef);
            await contextAttempt2.ContactPartyRefs.AddAsync(contactRef);
            await contextAttempt2.PartyCorrelations.AddAsync(orgCorrelation);
            await contextAttempt2.PartyCorrelations.AddAsync(personCorrelation);
            await contextAttempt2.IdempotencyReceipts.AddAsync(receipt);

            await contextAttempt2.SaveChangesAsync();
        }

        // Step 4: Verify persistence and recovery in a fresh isolated read context
        using (var readContext = CreateContext(tenantId))
        {
            var recoveredLead = await readContext.Leads.FindAsync(leadId);
            recoveredLead.Should().NotBeNull();
            recoveredLead!.OrganizationPartyId.Should().Be(orgPartyId);
            recoveredLead.PersonPartyId.Should().Be(personPartyId);
            recoveredLead.AccountId.Should().Be(accountRefId);

            var persistedAccountRef = await readContext.AccountPartyRefs.FindAsync(accountRefId);
            persistedAccountRef.Should().NotBeNull();
            persistedAccountRef!.PartyId.Should().Be(orgPartyId);
            persistedAccountRef.PartyTypeSnapshot.Should().Be(PartyTypeSnapshot.Organization);

            var persistedContactRef = await readContext.ContactPartyRefs.FindAsync(contactRefId);
            persistedContactRef.Should().NotBeNull();
            persistedContactRef!.PersonPartyId.Should().Be(personPartyId);
            persistedContactRef.PrimaryAccountId.Should().Be(accountRefId);

            var correlations = await readContext.PartyCorrelations
                .Where(c => c.CrmEntityId == leadId)
                .OrderBy(c => c.CorrelationKind)
                .ToListAsync();

            correlations.Should().HaveCount(2);
            correlations[0].CorrelationKind.Should().Be("OrganizationPartyLink");
            correlations[0].PartyId.Should().Be(orgPartyId);
            correlations[1].CorrelationKind.Should().Be("PersonPartyLink");
            correlations[1].PartyId.Should().Be(personPartyId);

            var persistedReceipt = await readContext.IdempotencyReceipts
                .FirstOrDefaultAsync(r => r.IdempotencyKeyHash == idempotencyKeyHash);
            persistedReceipt.Should().NotBeNull();
            persistedReceipt!.OperationKey.Should().Be("crm.leads.link-party");
            persistedReceipt.TargetEntityId.Should().Be(leadId);
            persistedReceipt.StatusCode.Should().Be(200);
        }
    }
}
