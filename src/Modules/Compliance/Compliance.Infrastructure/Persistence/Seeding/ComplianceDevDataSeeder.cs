using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for Compliance module.
/// Seeds immutable consent records across tenants for athletes, guardians, and staff.
/// </summary>
public class ComplianceDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "Compliance";
    public int Order => 120;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("ComplianceDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ComplianceDbContext>();

        var purposes = await context
            .ConsentPurposes.IgnoreQueryFilters()
            .AsNoTracking()
            .ToListAsync(ct);
        if (purposes.Count == 0)
        {
            logger.LogWarning(
                "No consent purposes found. Skipping compliance dev consent records."
            );
            return;
        }

        var youthDataPurpose =
            purposes.FirstOrDefault(p => p.Key == "youth_data_processing") ?? purposes.First();
        var coachEvalPurpose =
            purposes.FirstOrDefault(p => p.Key == "coach_evaluation") ?? purposes.First();
        var mediaCapturePurpose =
            purposes.FirstOrDefault(p => p.Key == "media_capture") ?? purposes.First();
        var emergencyPurpose =
            purposes.FirstOrDefault(p => p.Key == "emergency_contact") ?? purposes.First();

        var consentEntries = new[]
        {
            // Farouk granting guardian consent for Omar at Ahly
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SubjectType = SubjectType.CustomerAccount,
                SubjectId = DevSeedConstants.ParentFaroukContactId,
                PurposeId = youthDataPurpose.Id,
                Action = ConsentAction.Granted,
                Method = "onboarding_guardian_flow",
                Ip = "197.38.12.94",
            },
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SubjectType = SubjectType.CustomerAccount,
                SubjectId = DevSeedConstants.ParentFaroukContactId,
                PurposeId = emergencyPurpose.Id,
                Action = ConsentAction.Granted,
                Method = "onboarding_guardian_flow",
                Ip = "197.38.12.94",
            },
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SubjectType = SubjectType.CustomerAccount,
                SubjectId = DevSeedConstants.ParentFaroukContactId,
                PurposeId = mediaCapturePurpose.Id,
                Action = ConsentAction.Granted,
                Method = "onboarding_guardian_flow",
                Ip = "197.38.12.94",
            },
            // Coach Tarek consent at Ahly
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SubjectType = SubjectType.User,
                SubjectId = DevSeedConstants.CoachTarekContactId,
                PurposeId = coachEvalPurpose.Id,
                Action = ConsentAction.Granted,
                Method = "staff_onboarding",
                Ip = "156.204.88.12",
            },
            // Farouk granting guardian consent for Omar at Falcon (cross-tenant club)
            new
            {
                TenantId = DevSeedConstants.FalconTenantId,
                SubjectType = SubjectType.CustomerAccount,
                SubjectId = DevSeedConstants.ParentFaroukContactId,
                PurposeId = youthDataPurpose.Id,
                Action = ConsentAction.Granted,
                Method = "padel_academy_intake",
                Ip = "94.200.15.110",
            },
            // Physio Sarah consent at Falcon
            new
            {
                TenantId = DevSeedConstants.FalconTenantId,
                SubjectType = SubjectType.User,
                SubjectId = DevSeedConstants.PhysioSarahContactId,
                PurposeId = coachEvalPurpose.Id,
                Action = ConsentAction.Granted,
                Method = "medical_staff_contract",
                Ip = "94.200.15.112",
            },
            // Coach Ahmed Hassan consent at Arab Contractors FC
            new
            {
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                SubjectType = SubjectType.User,
                SubjectId = DevSeedConstants.AcfcCoachAhmedHassanPartyId,
                PurposeId = coachEvalPurpose.Id,
                Action = ConsentAction.Granted,
                Method = "staff_onboarding",
                Ip = "197.45.22.18",
            },
        };

        foreach (var c in consentEntries)
        {
            var exists = await context
                .ConsentRecords.IgnoreQueryFilters()
                .AnyAsync(
                    r =>
                        r.TenantId == c.TenantId
                        && r.SubjectId == c.SubjectId
                        && r.PurposeId == c.PurposeId,
                    ct
                );

            if (!exists)
            {
                var record = new ConsentRecord
                {
                    Id = Guid.NewGuid(),
                    TenantId = c.TenantId,
                    SubjectType = c.SubjectType,
                    SubjectId = c.SubjectId,
                    PurposeId = c.PurposeId,
                    Action = c.Action,
                    ConsentVersion = "v1.0",
                    CollectionMethod = c.Method,
                    IpAddress = c.Ip,
                    UserAgent =
                        "Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X) AppleWebKit/605.1.15",
                    RegulationBasis = "consent",
                    RecordedAt = DateTime.UtcNow.AddMonths(-3),
                    CreatedAt = DateTime.UtcNow.AddMonths(-3),
                };
                await context.ConsentRecords.AddAsync(record, ct);
            }
        }

        await context.SaveChangesAsync(ct);

        // ── 2. Data Subject Requests ──────────────────────────────────────────
        await SeedDataSubjectRequestsAsync(context, logger, ct);

        // ── 3. Data Inventory Items ───────────────────────────────────────────
        await SeedDataInventoryItemsAsync(context, logger, ct);

        // ── 4. Compliance Reports ─────────────────────────────────────────────
        await SeedComplianceReportsAsync(context, logger, ct);

        // ── 5. Retention Policies ─────────────────────────────────────────────
        await SeedRetentionPoliciesAsync(context, logger, ct);

        logger.LogInformation("Compliance dev data seeding complete ✅");
    }

    private static async Task<Guid> GetOrCreateRegulationProfileIdAsync(
        ComplianceDbContext context,
        CancellationToken ct
    )
    {
        var existing = await context
            .RegulationProfiles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(ct);
        if (existing != null)
        {
            return existing.Id;
        }

        var profile = new RegulationProfile
        {
            Id = Guid.NewGuid(),
            Code = "GDPR",
            Name = "General Data Protection Regulation (EU 2016/679)",
            Jurisdiction = "EU",
            DsrDeadlineDays = 30,
            CurrentConsentVersion = "1.0",
            IsActive = true,
            CreatedAt = DateTime.UtcNow.AddMonths(-12),
        };
        await context.RegulationProfiles.AddAsync(profile, ct);
        await context.SaveChangesAsync(ct);
        return profile.Id;
    }

    private static async Task SeedDataSubjectRequestsAsync(
        ComplianceDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        if (await context.DataSubjectRequests.IgnoreQueryFilters().AnyAsync(ct))
        {
            return;
        }

        var regId = await GetOrCreateRegulationProfileIdAsync(context, ct);

        var dsrs = new List<DataSubjectRequest>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                SubjectType = SubjectType.CustomerAccount,
                SubjectId = DevSeedConstants.ParentFaroukContactId,
                SubjectEmail = "farouk.parent@dev.local",
                RequestType = DsrRequestType.Export,
                RegulationProfileId = regId,
                Status = DsrStatus.Completed,
                Deadline = DateTime.UtcNow.AddDays(25),
                AssignedToUserId = DevSeedConstants.AhlySuperAdminId,
                Resolution =
                    "Full export bundle generated and encrypted download link dispatched to user email.",
                ExportFileUrl = "https://storage.scripe.local/dsr-exports/export-farouk-2026.zip",
                ExportGeneratedAt = DateTime.UtcNow.AddDays(-1),
                CreatedAt = DateTime.UtcNow.AddDays(-5),
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                SubjectType = SubjectType.CustomerAccount,
                SubjectId = DevSeedConstants.AthleteOmarContactId,
                SubjectEmail = "omar.farouk@ahly-dev.local",
                RequestType = DsrRequestType.Rectification,
                RegulationProfileId = regId,
                Status = DsrStatus.Pending,
                Deadline = DateTime.UtcNow.AddDays(20),
                AssignedToUserId = DevSeedConstants.AhlySuperAdminId,
                CreatedAt = DateTime.UtcNow.AddDays(-2),
            },
        };

        await context.DataSubjectRequests.AddRangeAsync(dsrs, ct);
        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded {Count} Data Subject Requests (DSR)", dsrs.Count);
    }

    private static async Task SeedDataInventoryItemsAsync(
        ComplianceDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        if (await context.DataInventoryItems.IgnoreQueryFilters().AnyAsync(ct))
        {
            return;
        }

        var items = new List<DataInventoryItem>
        {
            new()
            {
                Id = Guid.NewGuid(),
                ModuleName = "Contacts",
                EntityName = "PersonProfile",
                FieldName = "FullName",
                Description = "Full legal and display name for registered athletes and contacts",
                DataCategory = "Profile",
                LegalBasis = "Contract",
                IsAnonymizedOnErasure = true,
                IsIncludedInExport = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
            },
            new()
            {
                Id = Guid.NewGuid(),
                ModuleName = "Contacts",
                EntityName = "ContactPoint",
                FieldName = "Value",
                Description = "Phone numbers and email addresses for operational notifications",
                DataCategory = "Contact",
                LegalBasis = "Consent",
                IsAnonymizedOnErasure = true,
                IsIncludedInExport = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
            },
            new()
            {
                Id = Guid.NewGuid(),
                ModuleName = "Hrms",
                EntityName = "StaffMember",
                FieldName = "NationalId",
                Description = "Government national ID and labor contract references",
                DataCategory = "Profile",
                LegalBasis = "LegalObligation",
                IsAnonymizedOnErasure = true,
                IsIncludedInExport = false,
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
            },
            new()
            {
                Id = Guid.NewGuid(),
                ModuleName = "Finance",
                EntityName = "Invoice",
                FieldName = "CustomerTaxNumber",
                Description = "Commercial registration and tax ID on fiscal tax receipts",
                DataCategory = "Financial",
                LegalBasis = "LegalObligation",
                IsAnonymizedOnErasure = false,
                IsIncludedInExport = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
            },
        };

        await context.DataInventoryItems.AddRangeAsync(items, ct);
        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded {Count} Data Inventory Items", items.Count);
    }

    private static async Task SeedComplianceReportsAsync(
        ComplianceDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        if (await context.ComplianceReports.IgnoreQueryFilters().AnyAsync(ct))
        {
            return;
        }

        var regId = await GetOrCreateRegulationProfileIdAsync(context, ct);

        var reports = new List<ComplianceReport>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                ReportType = "ComplianceSummary",
                Title = "Q3 2026 GDPR & Youth Safeguarding Compliance Report",
                RegulationProfileId = regId,
                PeriodStart = DateTime.UtcNow.AddMonths(-3),
                PeriodEnd = DateTime.UtcNow,
                IsReady = true,
                FileUrl = "/storage/reports/compliance-q3-2026.pdf",
                FileSizeBytes = 1420500,
                GeneratedAt = DateTime.UtcNow.AddDays(-1),
                CreatedAt = DateTime.UtcNow.AddDays(-1),
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.FalconTenantId,
                ReportType = "ConsentAudit",
                Title = "Falcon Club Annual Consent Ledger & DSR SLA Verification",
                RegulationProfileId = regId,
                PeriodStart = DateTime.UtcNow.AddMonths(-6),
                PeriodEnd = DateTime.UtcNow,
                IsReady = true,
                FileUrl = "/storage/reports/falcon-consent-audit-2026.pdf",
                FileSizeBytes = 985000,
                GeneratedAt = DateTime.UtcNow.AddDays(-3),
                CreatedAt = DateTime.UtcNow.AddDays(-3),
            },
        };

        await context.ComplianceReports.AddRangeAsync(reports, ct);
        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded {Count} Compliance Reports", reports.Count);
    }

    private static async Task SeedRetentionPoliciesAsync(
        ComplianceDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        if (await context.RetentionPolicies.IgnoreQueryFilters().AnyAsync(ct))
        {
            return;
        }

        var regId = await GetOrCreateRegulationProfileIdAsync(context, ct);

        var policies = new List<RetentionPolicy>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = null,
                RegulationProfileId = regId,
                Name = "Statutory Financial Records (7 Years)",
                Description =
                    "Invoices, transactions, and fiscal ledger items preserved for tax audits",
                Category = RetentionCategory.Invoices,
                RetentionDays = 2555,
                MinRetentionDays = 365,
                MaxRetentionDays = 3650,
                ExpiryAction = "Anonymize",
                IsActive = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = null,
                RegulationProfileId = regId,
                Name = "Security Audit Logs (1 Year)",
                Description =
                    "Access, login, and administrative event logs preserved for security forensics",
                Category = RetentionCategory.AuditLogs,
                RetentionDays = 365,
                MinRetentionDays = 90,
                MaxRetentionDays = 730,
                ExpiryAction = "Delete",
                IsActive = true,
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
            },
        };

        await context.RetentionPolicies.AddRangeAsync(policies, ct);
        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded {Count} Retention Policies", policies.Count);
    }
}
