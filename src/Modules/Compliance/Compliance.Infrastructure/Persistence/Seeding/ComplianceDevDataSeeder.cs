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
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("ComplianceDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ComplianceDbContext>();

        var purposes = await context.ConsentPurposes.AsNoTracking().ToListAsync(ct);
        if (purposes.Count == 0)
        {
            logger.LogWarning("No consent purposes found. Skipping compliance dev consent records.");
            return;
        }

        var youthDataPurpose = purposes.FirstOrDefault(p => p.Key == "youth_data_processing") ?? purposes.First();
        var coachEvalPurpose = purposes.FirstOrDefault(p => p.Key == "coach_evaluation") ?? purposes.First();
        var mediaCapturePurpose = purposes.FirstOrDefault(p => p.Key == "media_capture") ?? purposes.First();
        var emergencyPurpose = purposes.FirstOrDefault(p => p.Key == "emergency_contact") ?? purposes.First();

        var consentEntries = new[]
        {
            // Farouk granting guardian consent for Omar at Ahly
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SubjectType = SubjectType.User,
                SubjectId = DevSeedConstants.ParentFaroukPartyId,
                PurposeId = youthDataPurpose.Id,
                Action = ConsentAction.Granted,
                Method = "onboarding_guardian_flow",
                Ip = "197.38.12.94"
            },
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SubjectType = SubjectType.User,
                SubjectId = DevSeedConstants.ParentFaroukPartyId,
                PurposeId = emergencyPurpose.Id,
                Action = ConsentAction.Granted,
                Method = "onboarding_guardian_flow",
                Ip = "197.38.12.94"
            },
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SubjectType = SubjectType.User,
                SubjectId = DevSeedConstants.ParentFaroukPartyId,
                PurposeId = mediaCapturePurpose.Id,
                Action = ConsentAction.Granted,
                Method = "onboarding_guardian_flow",
                Ip = "197.38.12.94"
            },
            // Coach Tarek consent at Ahly
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                SubjectType = SubjectType.Admin,
                SubjectId = DevSeedConstants.CoachTarekPartyId,
                PurposeId = coachEvalPurpose.Id,
                Action = ConsentAction.Granted,
                Method = "staff_onboarding",
                Ip = "156.204.88.12"
            },
            // Farouk granting guardian consent for Omar at Falcon (cross-tenant club)
            new
            {
                TenantId = DevSeedConstants.FalconTenantId,
                SubjectType = SubjectType.User,
                SubjectId = DevSeedConstants.ParentFaroukPartyId,
                PurposeId = youthDataPurpose.Id,
                Action = ConsentAction.Granted,
                Method = "padel_academy_intake",
                Ip = "94.200.15.110"
            },
            // Physio Sarah consent at Falcon
            new
            {
                TenantId = DevSeedConstants.FalconTenantId,
                SubjectType = SubjectType.Admin,
                SubjectId = DevSeedConstants.PhysioSarahPartyId,
                PurposeId = coachEvalPurpose.Id,
                Action = ConsentAction.Granted,
                Method = "medical_staff_contract",
                Ip = "94.200.15.112"
            }
        };

        foreach (var c in consentEntries)
        {
            var exists = await context.ConsentRecords.AnyAsync(
                r => r.TenantId == c.TenantId && r.SubjectId == c.SubjectId && r.PurposeId == c.PurposeId, ct);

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
                    UserAgent = "Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X) AppleWebKit/605.1.15",
                    RegulationBasis = "consent",
                    RecordedAt = DateTime.UtcNow.AddMonths(-3),
                    CreatedAt = DateTime.UtcNow.AddMonths(-3)
                };
                await context.ConsentRecords.AddAsync(record, ct);
            }
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation("Compliance dev data seeding complete ✅");
    }
}
