using Core.Infrastructure.Architecture;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CRM.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for CRM module.
/// Seeds rich, realistic leads across all 5 statuses (New, Working, Qualified, Converted, Disqualified),
/// linked PartyKernel projections (AccountPartyRef, ContactPartyRef, PartyCorrelations),
/// and commercial opportunities across all 5 active stages plus terminal Won and Lost deals
/// with complete audit-compliant stage transition history.
/// </summary>
public class CRMDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "CRM";
    public int Order => 80;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("CRMDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CRMDbContext>();

        logger.LogInformation("🌱 Seeding CRM development test data...");

        // Ensure Ahly CRM Manager and Sales Rep roles and personas exist
        await EnsureAhlyCrmUsersAndRolesAsync(serviceProvider, logger, ct);

        // Ensure default commercial pipelines exist across all tenants
        foreach (var tenantId in DevSeedConstants.AllTenantIds)
        {
            await CRMModuleSeeder.SeedDefaultPipelineAsync(context, logger, tenantId, ct);
        }

        // Seed data for Al-Ahly (Primary enterprise showcase tenant)
        await SeedAhlyCrmDataAsync(context, logger, ct);

        // Seed lighter data for City FC and Falcons
        await SeedCityCrmDataAsync(context, logger, ct);

        await context.SaveChangesAsync(ct);
        logger.LogInformation("CRM development seeding complete ✅");
    }

    /// <summary>
    /// Ensures Ahly CRM Manager and Sales Rep users and roles exist idempotently.
    /// Delegates to IdentityDevDataSeeder which owns the Identity schema and entities.
    /// </summary>
    public static async Task EnsureAhlyCrmUsersAndRolesAsync(IServiceProvider serviceProvider, ILogger logger, CancellationToken ct = default)
    {
        var identitySeeder = serviceProvider.GetServices<IModuleDevDataSeeder>().FirstOrDefault(s => s.ModuleName == "Identity");
        if (identitySeeder != null)
        {
            logger.LogInformation("Ensuring Ahly CRM Manager and Sales Rep roles and personas via IdentityDevDataSeeder...");
            await identitySeeder.SeedDevAsync(serviceProvider, ct);
        }
    }

    private static async Task SeedAhlyCrmDataAsync(CRMDbContext context, ILogger logger, CancellationToken ct)
    {
        var tenantId = DevSeedConstants.AhlyTenantId;
        var adminUserId = DevSeedConstants.AhlySuperAdminId;
        var utcNow = DateTime.UtcNow;

        var pipeline = await context.Pipelines
            .IgnoreQueryFilters()
            .Include(p => p.Stages)
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.Key == "default", ct);

        if (pipeline == null || pipeline.Stages.Count == 0)
        {
            logger.LogWarning("Default pipeline for tenant {TenantId} not found, skipping opportunity seed.", tenantId);
            return;
        }

        var stagesByKey = pipeline.Stages.ToDictionary(s => s.StageKey);
        var discoveryStage = stagesByKey["default.discovery"];
        var qualificationStage = stagesByKey["default.qualification"];
        var solutionFitStage = stagesByKey["default.solution_fit"];
        var proposalStage = stagesByKey["default.proposal"];
        var negotiationStage = stagesByKey["default.negotiation"];

        // ═════════════════════════════════════════════════════════════════════
        // 1. COMMERCIAL ACCOUNTS & CONTACTS (PartyKernel Projections)
        // ═════════════════════════════════════════════════════════════════════
        var account1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmAccountPartyRef", 1);
        if (!await context.AccountPartyRefs.IgnoreQueryFilters().AnyAsync(a => a.Id == account1Id, ct))
        {
            var account1 = new CrmAccountPartyRef
            {
                Id = account1Id,
                TenantId = tenantId,
                PartyId = DevSeedConstants.VendorProSportPartyId,
                PartyTypeSnapshot = PartyTypeSnapshot.Organization,
                CommercialTierCode = "Enterprise",
                PreferredCurrencyCode = "EGP",
                OwnerUserId = adminUserId,
                CommercialNotes = "Official kit & equipment partner for youth and senior divisions.",
                CreatedAt = utcNow.AddMonths(-3),
                ModifiedAt = utcNow.AddMonths(-1)
            };
            await context.AccountPartyRefs.AddAsync(account1, ct);

            await context.PartyCorrelations.AddAsync(new CrmPartyOperationCorrelation
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                CrmEntityType = "AccountPartyRef",
                CrmEntityId = account1Id,
                PartyId = DevSeedConstants.VendorProSportPartyId,
                CorrelationKind = "DirectLink",
                CorrelatedAtUtc = utcNow.AddMonths(-3),
                CreatedAt = utcNow.AddMonths(-3),
                ModifiedAt = utcNow.AddMonths(-3)
            }, ct);
        }

        var contact1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmContactPartyRef", 1);
        if (!await context.ContactPartyRefs.IgnoreQueryFilters().AnyAsync(c => c.Id == contact1Id, ct))
        {
            var contact1 = new CrmContactPartyRef
            {
                Id = contact1Id,
                TenantId = tenantId,
                PersonPartyId = DevSeedConstants.CoachTarekPartyId,
                PrimaryAccountId = account1Id,
                JobTitleSnapshot = "Technical Director",
                DepartmentName = "Commercial Operations",
                OwnerUserId = adminUserId,
                CommercialNotes = "Key technical evaluator for commercial and sponsorship contracts.",
                CreatedAt = utcNow.AddMonths(-3),
                ModifiedAt = utcNow.AddMonths(-1)
            };
            await context.ContactPartyRefs.AddAsync(contact1, ct);

            await context.PartyCorrelations.AddAsync(new CrmPartyOperationCorrelation
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                CrmEntityType = "ContactPartyRef",
                CrmEntityId = contact1Id,
                PartyId = DevSeedConstants.CoachTarekPartyId,
                CorrelationKind = "DirectLink",
                CorrelatedAtUtc = utcNow.AddMonths(-3),
                CreatedAt = utcNow.AddMonths(-3),
                ModifiedAt = utcNow.AddMonths(-3)
            }, ct);
        }

        var contact2Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmContactPartyRef", 2);
        if (!await context.ContactPartyRefs.IgnoreQueryFilters().AnyAsync(c => c.Id == contact2Id, ct))
        {
            var contact2 = new CrmContactPartyRef
            {
                Id = contact2Id,
                TenantId = tenantId,
                PersonPartyId = DevSeedConstants.ParentFaroukPartyId,
                PrimaryAccountId = account1Id,
                JobTitleSnapshot = "Managing Director",
                DepartmentName = "Executive Board",
                OwnerUserId = adminUserId,
                CommercialNotes = "Authorized signatory for commercial sponsorships.",
                CreatedAt = utcNow.AddMonths(-2),
                ModifiedAt = utcNow.AddMonths(-1)
            };
            await context.ContactPartyRefs.AddAsync(contact2, ct);
        }

        // ═════════════════════════════════════════════════════════════════════
        // 2. REALISTIC LEADS ACROSS 5 LIFECYCLE STATUSES
        // ═════════════════════════════════════════════════════════════════════
        var leadNewId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 1);
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == leadNewId, ct))
        {
            await context.Leads.AddAsync(new CrmLead
            {
                Id = leadNewId,
                TenantId = tenantId,
                Title = "Corporate Academy Group Sponsorship 2027",
                CompanyName = "Red Sea Logistics Group",
                ContactName = "Amr Mansour",
                FirstName = "Amr",
                LastName = "Mansour",
                Email = "amr.mansour@redsealogistics.example",
                Phone = "+201012345678",
                EstimatedValue = 180000m,
                Currency = "EGP",
                Source = "Inbound Web",
                Notes = "Interested in branding rights for the youth academy season.",
                Status = LeadStatus.New,
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-2),
                ModifiedAt = utcNow.AddDays(-2)
            }, ct);
        }

        var leadWorkingId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 2);
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == leadWorkingId, ct))
        {
            await context.Leads.AddAsync(new CrmLead
            {
                Id = leadWorkingId,
                TenantId = tenantId,
                Title = "Summer Football Camp Group Booking",
                CompanyName = "Modern English School Cairo",
                ContactName = "Laila El-Gammal",
                FirstName = "Laila",
                LastName = "El-Gammal",
                Email = "laila.g@mescairo.example",
                Phone = "+201023456789",
                EstimatedValue = 95000m,
                Currency = "EGP",
                Source = "Referral",
                Notes = "Meeting scheduled for next Tuesday with athletics coordinator.",
                Status = LeadStatus.Working,
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-5),
                ModifiedAt = utcNow.AddDays(-1)
            }, ct);
        }

        var leadQualifiedId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 3);
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == leadQualifiedId, ct))
        {
            await context.Leads.AddAsync(new CrmLead
            {
                Id = leadQualifiedId,
                TenantId = tenantId,
                Title = "VIP Executive Pitch Hospitality Package",
                CompanyName = "Nile Valley Capital",
                ContactName = "Sherif Hashem",
                FirstName = "Sherif",
                LastName = "Hashem",
                Email = "s.hashem@nilevalley.example",
                Phone = "+201034567890",
                EstimatedValue = 320000m,
                Currency = "EGP",
                Source = "Direct Contact",
                Notes = "Budget approved by board. Proceeding to formal proposal.",
                Status = LeadStatus.Qualified,
                QualificationDecision = QualificationDecision.Qualified,
                QualifiedAtUtc = utcNow.AddDays(-3),
                QualifiedByUserId = adminUserId,
                QualificationNotes = "Commercial terms align with Q1 VIP inventory.",
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-10),
                ModifiedAt = utcNow.AddDays(-3)
            }, ct);
        }

        var leadConvertedId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 4);
        var convertedOppId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 1);
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == leadConvertedId, ct))
        {
            await context.Leads.AddAsync(new CrmLead
            {
                Id = leadConvertedId,
                TenantId = tenantId,
                Title = "Kit & Apparel Multi-Year Partnership",
                CompanyName = "ProSport Athletic Equipment",
                ContactName = "Tarek El-Sayed",
                FirstName = "Tarek",
                LastName = "El-Sayed",
                Email = "tarek.coach@scripe-dev.local",
                Phone = "+201001122334",
                EstimatedValue = 750000m,
                Currency = "EGP",
                Source = "Partner Network",
                Status = LeadStatus.Converted,
                ConvertedAccountId = account1Id,
                ConvertedContactId = contact1Id,
                ConvertedOpportunityId = convertedOppId,
                QualifiedAtUtc = utcNow.AddDays(-14),
                QualifiedByUserId = adminUserId,
                QualificationDecision = QualificationDecision.Qualified,
                OwnerUserId = adminUserId,
                OrganizationPartyId = DevSeedConstants.VendorProSportPartyId,
                PersonPartyId = DevSeedConstants.CoachTarekPartyId,
                CreatedAt = utcNow.AddDays(-20),
                ModifiedAt = utcNow.AddDays(-14)
            }, ct);
        }

        var leadDisqualifiedId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmLead", 5);
        if (!await context.Leads.IgnoreQueryFilters().AnyAsync(l => l.Id == leadDisqualifiedId, ct))
        {
            await context.Leads.AddAsync(new CrmLead
            {
                Id = leadDisqualifiedId,
                TenantId = tenantId,
                Title = "Single Pitch Weekend Tournament Hire",
                CompanyName = "Amateur Sunday League",
                ContactName = "Karim Zaki",
                FirstName = "Karim",
                LastName = "Zaki",
                Email = "karim.zaki@freemail.example",
                Phone = "+201056789012",
                EstimatedValue = 12000m,
                Currency = "EGP",
                Source = "Inbound Web",
                Status = LeadStatus.Disqualified,
                DisqualificationReason = "Budget below minimum enterprise threshold and weekend availability fully booked.",
                DisqualificationReasonCode = "BUDGET_MISALIGNMENT",
                DisqualifiedAtUtc = utcNow.AddDays(-7),
                QualificationDecision = QualificationDecision.Disqualified,
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-15),
                ModifiedAt = utcNow.AddDays(-7)
            }, ct);
        }

        // ═════════════════════════════════════════════════════════════════════
        // 3. RICH OPPORTUNITIES ACROSS 5 ACTIVE STAGES + WON + LOST
        // ═════════════════════════════════════════════════════════════════════

        // Opportunity 1: Active in Discovery (Stage 1)
        var opp1Id = convertedOppId;
        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == opp1Id, ct))
        {
            var opp1 = new CrmOpportunity
            {
                Id = opp1Id,
                TenantId = tenantId,
                Title = "ProSport Official Gear Sponsorship 2026/27",
                DealKind = DealKind.NewBusiness,
                LeadId = leadConvertedId,
                AccountId = account1Id,
                PartyId = DevSeedConstants.VendorProSportPartyId,
                PipelineId = pipeline.Id,
                StageId = discoveryStage.Id,
                StageKey = discoveryStage.StageKey,
                StageLabelEnSnapshot = discoveryStage.LabelEn,
                StageLabelArSnapshot = discoveryStage.LabelAr,
                PipelineVersionSnapshot = 1,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 450000m,
                CurrencyCode = "EGP",
                TargetCloseDate = utcNow.AddMonths(2),
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-14),
                ModifiedAt = utcNow.AddDays(-14)
            };
            await context.Opportunities.AddAsync(opp1, ct);

            await context.OpportunityStageHistory.AddAsync(new CrmOpportunityStageHistory
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                OpportunityId = opp1Id,
                PipelineId = pipeline.Id,
                PipelineVersion = 1,
                FromStageKey = null,
                ToStageKey = discoveryStage.StageKey,
                FromStageLabelEnSnapshot = null,
                ToStageLabelEnSnapshot = discoveryStage.LabelEn,
                ToStageLabelArSnapshot = discoveryStage.LabelAr,
                FromStatus = OpportunityStatus.Open,
                ToStatus = OpportunityStatus.Open,
                TransitionKind = OpportunityStageTransitionKind.Created,
                UsedStageOverride = false,
                Reason = "Initial intake upon conversion from Lead.",
                ActorUserId = adminUserId,
                OccurredAtUtc = utcNow.AddDays(-14)
            }, ct);
        }

        // Opportunity 2: Active in Qualification (Stage 2) - Owned by Ahly CRM Sales Rep for FLS & Persona testing
        var opp2Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 2);
        var existingOpp2 = await context.Opportunities.IgnoreQueryFilters().FirstOrDefaultAsync(o => o.Id == opp2Id, ct);
        if (existingOpp2 != null)
        {
            existingOpp2.OwnerUserId = DevSeedConstants.AhlyCrmSalesRepAdminId;
        }
        else
        {
            var opp2 = new CrmOpportunity
            {
                Id = opp2Id,
                TenantId = tenantId,
                Title = "Telecom Egypt Academy Technology Partnership",
                DealKind = DealKind.NewBusiness,
                AccountId = account1Id,
                PartyId = DevSeedConstants.VendorProSportPartyId,
                PipelineId = pipeline.Id,
                StageId = qualificationStage.Id,
                StageKey = qualificationStage.StageKey,
                StageLabelEnSnapshot = qualificationStage.LabelEn,
                StageLabelArSnapshot = qualificationStage.LabelAr,
                PipelineVersionSnapshot = 1,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 850000m,
                CurrencyCode = "EGP",
                TargetCloseDate = utcNow.AddMonths(1),
                OwnerUserId = DevSeedConstants.AhlyCrmSalesRepAdminId,
                CreatedAt = utcNow.AddDays(-18),
                ModifiedAt = utcNow.AddDays(-10)
            };
            await context.Opportunities.AddAsync(opp2, ct);

            await context.OpportunityStageHistory.AddRangeAsync(
                new CrmOpportunityStageHistory
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    OpportunityId = opp2Id,
                    PipelineId = pipeline.Id,
                    PipelineVersion = 1,
                    FromStageKey = null,
                    ToStageKey = discoveryStage.StageKey,
                    ToStageLabelEnSnapshot = discoveryStage.LabelEn,
                    ToStageLabelArSnapshot = discoveryStage.LabelAr,
                    FromStatus = OpportunityStatus.Open,
                    ToStatus = OpportunityStatus.Open,
                    TransitionKind = OpportunityStageTransitionKind.Created,
                    Reason = "Direct intake.",
                    ActorUserId = adminUserId,
                    OccurredAtUtc = utcNow.AddDays(-18)
                },
                new CrmOpportunityStageHistory
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    OpportunityId = opp2Id,
                    PipelineId = pipeline.Id,
                    PipelineVersion = 1,
                    FromStageKey = discoveryStage.StageKey,
                    ToStageKey = qualificationStage.StageKey,
                    FromStageLabelEnSnapshot = discoveryStage.LabelEn,
                    FromStageLabelArSnapshot = discoveryStage.LabelAr,
                    ToStageLabelEnSnapshot = qualificationStage.LabelEn,
                    ToStageLabelArSnapshot = qualificationStage.LabelAr,
                    FromStatus = OpportunityStatus.Open,
                    ToStatus = OpportunityStatus.Open,
                    TransitionKind = OpportunityStageTransitionKind.AdjacentForward,
                    Reason = "Qualification criteria met.",
                    ActorUserId = adminUserId,
                    OccurredAtUtc = utcNow.AddDays(-10)
                }
            );
        }

        // Opportunity 3: Active in Solution Fit (Stage 3)
        var opp3Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 3);
        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == opp3Id, ct))
        {
            var opp3 = new CrmOpportunity
            {
                Id = opp3Id,
                TenantId = tenantId,
                Title = "National Bank Facility Naming Rights",
                DealKind = DealKind.Renewal,
                AccountId = account1Id,
                PartyId = DevSeedConstants.VendorProSportPartyId,
                PipelineId = pipeline.Id,
                StageId = solutionFitStage.Id,
                StageKey = solutionFitStage.StageKey,
                StageLabelEnSnapshot = solutionFitStage.LabelEn,
                StageLabelArSnapshot = solutionFitStage.LabelAr,
                PipelineVersionSnapshot = 1,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 1500000m,
                CurrencyCode = "EGP",
                TargetCloseDate = utcNow.AddDays(45),
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-25),
                ModifiedAt = utcNow.AddDays(-8)
            };
            await context.Opportunities.AddAsync(opp3, ct);

            await context.OpportunityStageHistory.AddRangeAsync(
                new CrmOpportunityStageHistory
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    OpportunityId = opp3Id,
                    PipelineId = pipeline.Id,
                    PipelineVersion = 1,
                    FromStageKey = null,
                    ToStageKey = discoveryStage.StageKey,
                    ToStageLabelEnSnapshot = discoveryStage.LabelEn,
                    ToStageLabelArSnapshot = discoveryStage.LabelAr,
                    FromStatus = OpportunityStatus.Open,
                    ToStatus = OpportunityStatus.Open,
                    TransitionKind = OpportunityStageTransitionKind.Created,
                    Reason = "Annual contract renewal cycle.",
                    ActorUserId = adminUserId,
                    OccurredAtUtc = utcNow.AddDays(-25)
                },
                new CrmOpportunityStageHistory
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    OpportunityId = opp3Id,
                    PipelineId = pipeline.Id,
                    PipelineVersion = 1,
                    FromStageKey = discoveryStage.StageKey,
                    ToStageKey = qualificationStage.StageKey,
                    FromStageLabelEnSnapshot = discoveryStage.LabelEn,
                    ToStageLabelEnSnapshot = qualificationStage.LabelEn,
                    FromStatus = OpportunityStatus.Open,
                    ToStatus = OpportunityStatus.Open,
                    TransitionKind = OpportunityStageTransitionKind.AdjacentForward,
                    Reason = "Qualification confirmed.",
                    ActorUserId = adminUserId,
                    OccurredAtUtc = utcNow.AddDays(-15)
                },
                new CrmOpportunityStageHistory
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    OpportunityId = opp3Id,
                    PipelineId = pipeline.Id,
                    PipelineVersion = 1,
                    FromStageKey = qualificationStage.StageKey,
                    ToStageKey = solutionFitStage.StageKey,
                    FromStageLabelEnSnapshot = qualificationStage.LabelEn,
                    ToStageLabelEnSnapshot = solutionFitStage.LabelEn,
                    FromStatus = OpportunityStatus.Open,
                    ToStatus = OpportunityStatus.Open,
                    TransitionKind = OpportunityStageTransitionKind.AdjacentForward,
                    Reason = "Naming rights inventory scope aligned.",
                    ActorUserId = adminUserId,
                    OccurredAtUtc = utcNow.AddDays(-8)
                }
            );
        }

        // Opportunity 4: Active in Proposal (Stage 4)
        var opp4Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 4);
        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == opp4Id, ct))
        {
            var opp4 = new CrmOpportunity
            {
                Id = opp4Id,
                TenantId = tenantId,
                Title = "Global Energy Annual Pitch Advertising",
                DealKind = DealKind.NewBusiness,
                AccountId = account1Id,
                PartyId = DevSeedConstants.VendorProSportPartyId,
                PipelineId = pipeline.Id,
                StageId = proposalStage.Id,
                StageKey = proposalStage.StageKey,
                StageLabelEnSnapshot = proposalStage.LabelEn,
                StageLabelArSnapshot = proposalStage.LabelAr,
                PipelineVersionSnapshot = 1,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 620000m,
                CurrencyCode = "EGP",
                TargetCloseDate = utcNow.AddDays(20),
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-30),
                ModifiedAt = utcNow.AddDays(-4)
            };
            await context.Opportunities.AddAsync(opp4, ct);

            await context.OpportunityStageHistory.AddRangeAsync(
                new CrmOpportunityStageHistory
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    OpportunityId = opp4Id,
                    PipelineId = pipeline.Id,
                    PipelineVersion = 1,
                    FromStageKey = null,
                    ToStageKey = discoveryStage.StageKey,
                    ToStageLabelEnSnapshot = discoveryStage.LabelEn,
                    FromStatus = OpportunityStatus.Open,
                    ToStatus = OpportunityStatus.Open,
                    TransitionKind = OpportunityStageTransitionKind.Created,
                    ActorUserId = adminUserId,
                    OccurredAtUtc = utcNow.AddDays(-30)
                },
                new CrmOpportunityStageHistory
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    OpportunityId = opp4Id,
                    PipelineId = pipeline.Id,
                    PipelineVersion = 1,
                    FromStageKey = discoveryStage.StageKey,
                    ToStageKey = proposalStage.StageKey,
                    FromStageLabelEnSnapshot = discoveryStage.LabelEn,
                    ToStageLabelEnSnapshot = proposalStage.LabelEn,
                    FromStatus = OpportunityStatus.Open,
                    ToStatus = OpportunityStatus.Open,
                    TransitionKind = OpportunityStageTransitionKind.OverrideSkipForward,
                    UsedStageOverride = true,
                    Reason = "Accelerated fast-track approval per commercial director.",
                    ActorUserId = adminUserId,
                    OccurredAtUtc = utcNow.AddDays(-4)
                }
            );
        }

        // Opportunity 5: Active in Negotiation (Stage 5)
        var opp5Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 5);
        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == opp5Id, ct))
        {
            var opp5 = new CrmOpportunity
            {
                Id = opp5Id,
                TenantId = tenantId,
                Title = "Pharma Health Academy Wellness Sponsorship",
                DealKind = DealKind.Expansion,
                AccountId = account1Id,
                PartyId = DevSeedConstants.VendorProSportPartyId,
                PipelineId = pipeline.Id,
                StageId = negotiationStage.Id,
                StageKey = negotiationStage.StageKey,
                StageLabelEnSnapshot = negotiationStage.LabelEn,
                StageLabelArSnapshot = negotiationStage.LabelAr,
                PipelineVersionSnapshot = 1,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 380000m,
                CurrencyCode = "EGP",
                TargetCloseDate = utcNow.AddDays(10),
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-40),
                ModifiedAt = utcNow.AddDays(-2)
            };
            await context.Opportunities.AddAsync(opp5, ct);

            await context.OpportunityStageHistory.AddAsync(new CrmOpportunityStageHistory
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                OpportunityId = opp5Id,
                PipelineId = pipeline.Id,
                PipelineVersion = 1,
                FromStageKey = proposalStage.StageKey,
                ToStageKey = negotiationStage.StageKey,
                FromStageLabelEnSnapshot = proposalStage.LabelEn,
                ToStageLabelEnSnapshot = negotiationStage.LabelEn,
                FromStatus = OpportunityStatus.Open,
                ToStatus = OpportunityStatus.Open,
                TransitionKind = OpportunityStageTransitionKind.AdjacentForward,
                Reason = "Final commercial clauses under legal review.",
                ActorUserId = adminUserId,
                OccurredAtUtc = utcNow.AddDays(-2)
            }, ct);
        }

        // Opportunity 6: Won Closed Deal
        var opp6Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 6);
        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == opp6Id, ct))
        {
            var opp6 = new CrmOpportunity
            {
                Id = opp6Id,
                TenantId = tenantId,
                Title = "Cairo Beverage Co. Official Hydration Partner",
                DealKind = DealKind.NewBusiness,
                AccountId = account1Id,
                PartyId = DevSeedConstants.VendorProSportPartyId,
                PipelineId = pipeline.Id,
                StageId = negotiationStage.Id,
                StageKey = negotiationStage.StageKey,
                StageLabelEnSnapshot = negotiationStage.LabelEn,
                StageLabelArSnapshot = negotiationStage.LabelAr,
                PipelineVersionSnapshot = 1,
                LastActiveStageKey = negotiationStage.StageKey,
                Status = OpportunityStatus.Won,
                EstimatedAmount = 500000m,
                CurrencyCode = "EGP",
                TargetCloseDate = utcNow.AddDays(-5),
                ClosedAtUtc = utcNow.AddDays(-2),
                ClosedByUserId = adminUserId,
                CloseNotes = "Multi-year hydration contract finalized and signed by club executive board.",
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-60),
                ModifiedAt = utcNow.AddDays(-2)
            };
            await context.Opportunities.AddAsync(opp6, ct);

            await context.OpportunityStageHistory.AddAsync(new CrmOpportunityStageHistory
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                OpportunityId = opp6Id,
                PipelineId = pipeline.Id,
                PipelineVersion = 1,
                FromStageKey = negotiationStage.StageKey,
                ToStageKey = negotiationStage.StageKey,
                FromStageLabelEnSnapshot = negotiationStage.LabelEn,
                ToStageLabelEnSnapshot = negotiationStage.LabelEn,
                FromStatus = OpportunityStatus.Open,
                ToStatus = OpportunityStatus.Won,
                TransitionKind = OpportunityStageTransitionKind.ClosedWon,
                Reason = "Contract signed and deposit received.",
                ActorUserId = adminUserId,
                OccurredAtUtc = utcNow.AddDays(-2)
            }, ct);
        }

        // Opportunity 7: Lost Closed Deal
        var opp7Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 7);
        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == opp7Id, ct))
        {
            var opp7 = new CrmOpportunity
            {
                Id = opp7Id,
                TenantId = tenantId,
                Title = "Delta Logistics Academy Transport Fleet",
                DealKind = DealKind.NewBusiness,
                AccountId = account1Id,
                PartyId = DevSeedConstants.VendorProSportPartyId,
                PipelineId = pipeline.Id,
                StageId = proposalStage.Id,
                StageKey = proposalStage.StageKey,
                StageLabelEnSnapshot = proposalStage.LabelEn,
                StageLabelArSnapshot = proposalStage.LabelAr,
                PipelineVersionSnapshot = 1,
                LastActiveStageKey = proposalStage.StageKey,
                Status = OpportunityStatus.Lost,
                EstimatedAmount = 220000m,
                CurrencyCode = "EGP",
                TargetCloseDate = utcNow.AddDays(-10),
                ClosedAtUtc = utcNow.AddDays(-6),
                ClosedByUserId = adminUserId,
                LossReasonCode = "PRICE_COMPETITOR",
                CompetitorName = "TransCairo Fleet Solutions",
                CloseNotes = "Competitor offered subsidized maintenance package that we could not match.",
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-50),
                ModifiedAt = utcNow.AddDays(-6)
            };
            await context.Opportunities.AddAsync(opp7, ct);

            await context.OpportunityStageHistory.AddAsync(new CrmOpportunityStageHistory
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                OpportunityId = opp7Id,
                PipelineId = pipeline.Id,
                PipelineVersion = 1,
                FromStageKey = proposalStage.StageKey,
                ToStageKey = proposalStage.StageKey,
                FromStageLabelEnSnapshot = proposalStage.LabelEn,
                ToStageLabelEnSnapshot = proposalStage.LabelEn,
                FromStatus = OpportunityStatus.Open,
                ToStatus = OpportunityStatus.Lost,
                TransitionKind = OpportunityStageTransitionKind.ClosedLost,
                Reason = "Competitor pricing advantage.",
                ActorUserId = adminUserId,
                OccurredAtUtc = utcNow.AddDays(-6)
            }, ct);
        }

        // ═════════════════════════════════════════════════════════════════════
        // 4. REALISTIC APPEND-ONLY SALES ACTIVITIES (SCRIPE-739 / D5/B)
        // ═════════════════════════════════════════════════════════════════════
        var act1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmSalesActivity", 1);
        if (!await context.SalesActivities.IgnoreQueryFilters().AnyAsync(a => a.Id == act1Id, ct))
        {
            await context.SalesActivities.AddAsync(new CrmSalesActivity
            {
                Id = act1Id,
                TenantId = tenantId,
                AccountId = account1Id,
                PartyId = DevSeedConstants.VendorProSportPartyId,
                ActivityKind = SalesActivityKind.Note,
                Summary = "Executive alignment on annual kit supply and sponsorship structure",
                BodyText = "Met with Farouk Abdel-Rahman at Ahly Gezira headquarters. Agreed in principle to extend youth kits and first team accessories through 2027.",
                ContainsPii = false,
                ActorUserId = adminUserId,
                ActorDisplaySnapshot = "Ahmed El-Shenawy (Commercial Director)",
                OccurredAtUtc = utcNow.AddDays(-20),
                IsActive = true
            }, ct);
        }

        var act2Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmSalesActivity", 2);
        if (!await context.SalesActivities.IgnoreQueryFilters().AnyAsync(a => a.Id == act2Id, ct))
        {
            await context.SalesActivities.AddAsync(new CrmSalesActivity
            {
                Id = act2Id,
                TenantId = tenantId,
                AccountId = account1Id,
                OpportunityId = opp1Id,
                PartyId = DevSeedConstants.VendorProSportPartyId,
                ActivityKind = SalesActivityKind.MeetingLog,
                Summary = "Official contract signing and marketing activation review",
                BodyText = "Full execution ceremony attended by board members. 500,000 EGP agreement finalized with initial 40% advance milestone.",
                ContainsPii = false,
                ActorUserId = adminUserId,
                ActorDisplaySnapshot = "Ahmed El-Shenawy (Commercial Director)",
                OccurredAtUtc = utcNow.AddDays(-5),
                IsActive = true
            }, ct);
        }

        var act3Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmSalesActivity", 3);
        if (!await context.SalesActivities.IgnoreQueryFilters().AnyAsync(a => a.Id == act3Id, ct))
        {
            await context.SalesActivities.AddAsync(new CrmSalesActivity
            {
                Id = act3Id,
                TenantId = tenantId,
                LeadId = leadNewId,
                ActivityKind = SalesActivityKind.CallLog,
                Summary = "Inbound qualification call with Amr Mansour",
                BodyText = "Spoke for 25 minutes regarding branding inventory on youth pitches. Requested formal rate card and deck.",
                ContainsPii = false,
                ActorUserId = adminUserId,
                ActorDisplaySnapshot = "Ahmed El-Shenawy (Commercial Director)",
                OccurredAtUtc = utcNow.AddDays(-1),
                IsActive = true
            }, ct);
        }

        var act4Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmSalesActivity", 4);
        var act4WorkItemId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmFollowUpWorkItem", 1);
        var existingAct4 = await context.SalesActivities.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.Id == act4Id, ct);
        if (existingAct4 == null)
        {
            await context.SalesActivities.AddAsync(new CrmSalesActivity
            {
                Id = act4Id,
                TenantId = tenantId,
                OpportunityId = opp2Id,
                ActivityKind = SalesActivityKind.FollowUpLinked,
                Summary = "Follow-up scheduled: Send updated cloud deployment specification",
                BodyText = "Technical team requested final architecture diagram before formal sign-off.",
                WorkItemRefId = act4WorkItemId,
                ContainsPii = false,
                ActorUserId = DevSeedConstants.AhlyCrmSalesRepAdminId,
                ActorDisplaySnapshot = "Tamer Hosny (Sales Executive)",
                OccurredAtUtc = utcNow.AddHours(-12),
                IsActive = true
            }, ct);
        }
        else if (existingAct4.WorkItemRefId != act4WorkItemId)
        {
            existingAct4.WorkItemRefId = act4WorkItemId;
        }
    }

    private static async Task SeedCityCrmDataAsync(CRMDbContext context, ILogger logger, CancellationToken ct)
    {
        var tenantId = DevSeedConstants.CityTenantId;
        var adminUserId = DevSeedConstants.CitySuperAdminId;
        var utcNow = DateTime.UtcNow;

        var pipeline = await context.Pipelines
            .IgnoreQueryFilters()
            .Include(p => p.Stages)
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.Key == "default", ct);

        if (pipeline == null || pipeline.Stages.Count == 0) return;

        var discoveryStage = pipeline.Stages.FirstOrDefault(s => s.StageKey == "default.discovery");
        if (discoveryStage == null) return;

        var oppId = DevSeedConstants.CreateDeterministicGuid(tenantId, "CrmOpportunity", 1);
        if (!await context.Opportunities.IgnoreQueryFilters().AnyAsync(o => o.Id == oppId, ct))
        {
            var opp = new CrmOpportunity
            {
                Id = oppId,
                TenantId = tenantId,
                Title = "City FC Performance Analytics Software License",
                DealKind = DealKind.NewBusiness,
                PipelineId = pipeline.Id,
                StageId = discoveryStage.Id,
                StageKey = discoveryStage.StageKey,
                StageLabelEnSnapshot = discoveryStage.LabelEn,
                StageLabelArSnapshot = discoveryStage.LabelAr,
                PipelineVersionSnapshot = 1,
                Status = OpportunityStatus.Open,
                EstimatedAmount = 65000m,
                CurrencyCode = "SAR",
                TargetCloseDate = utcNow.AddMonths(1),
                OwnerUserId = adminUserId,
                CreatedAt = utcNow.AddDays(-3),
                ModifiedAt = utcNow.AddDays(-3)
            };
            await context.Opportunities.AddAsync(opp, ct);
        }
    }
}
