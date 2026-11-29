using Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Compliance.Infrastructure.Persistence.Seeding;

/// <summary>
/// Defines utility methods and parameters for the public component within the identity, billing, or system layers.
/// </summary>
public static class ConsentPurposeSeeder
{
    public static async Task EnsureAsync(
        ComplianceDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        if (!await context.ConsentPurposes.AnyAsync(ct))
        {
            var dbGdpr = await context.RegulationProfiles.FirstOrDefaultAsync(
                r => r.Code == "GDPR",
                ct
            );
            if (dbGdpr != null)
            {
                context.ConsentPurposes.AddRange(
                    new ConsentPurpose
                    {
                        RegulationProfileId = dbGdpr.Id,
                        Key = "essential",
                        Name = "Essential Services",
                        Description = "Required for the platform to function.",
                        LegalBasis = "contract",
                        IsRequired = true,
                        SortOrder = 1,
                    },
                    new ConsentPurpose
                    {
                        RegulationProfileId = dbGdpr.Id,
                        Key = "marketing",
                        Name = "Marketing Communications",
                        Description = "Allows us to send you promotional emails.",
                        LegalBasis = "consent",
                        IsRequired = false,
                        SortOrder = 2,
                    },
                    new ConsentPurpose
                    {
                        RegulationProfileId = dbGdpr.Id,
                        Key = "analytics",
                        Name = "Data Analytics",
                        Description = "Helps us improve the platform by analyzing usage.",
                        LegalBasis = "consent",
                        IsRequired = false,
                        SortOrder = 3,
                    }
                );
                logger.LogInformation("Seeded GDPR consent purposes.");
                await context.SaveChangesAsync(ct);
            }
        }

        await EnsureSportsOperationsPurposesAsync(context, logger, ct);
    }

    /// <summary>
    /// Additive, per-key idempotent seed of the Sports Operations OS consent purposes
    /// required by Release 1 youth/academy workflows (2C) and coach evidence (2D).
    /// Safe on both a fresh database and an upgrade from the Phase 1 baseline — only
    /// missing keys are inserted; existing purposes are never mutated.
    /// </summary>
    private static async Task EnsureSportsOperationsPurposesAsync(
        ComplianceDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var gdpr = await context.RegulationProfiles.FirstOrDefaultAsync(r => r.Code == "GDPR", ct);
        if (gdpr == null)
        {
            return;
        }

        // (Key, Name, NameAr, Description, LegalBasis, IsRequired, SortOrder)
        var required = new (
            string Key,
            string Name,
            string NameAr,
            string Description,
            string LegalBasis,
            bool IsRequired,
            int SortOrder
        )[]
        {
            (
                "academy_enrollment",
                "Academy Enrollment",
                "التسجيل في الأكاديمية",
                "Processing an athlete's data to manage academy enrollment and participation.",
                "contract",
                true,
                10
            ),
            (
                "youth_data_processing",
                "Youth Data Processing",
                "معالجة بيانات القُصّر",
                "Guardian consent to process a minor athlete's personal and participation data.",
                "consent",
                true,
                11
            ),
            (
                "coach_evaluation",
                "Coaching Evaluation & Evidence",
                "التقييم والأدلة التدريبية",
                "Processing performance evaluations, assessments, and coaching evidence for an athlete.",
                "legitimate_interest",
                false,
                12
            ),
            (
                "media_capture",
                "Training Media Capture",
                "التقاط وسائط التدريب",
                "Capturing photos or video of an athlete during training for coaching purposes.",
                "consent",
                false,
                13
            ),
            (
                "emergency_contact",
                "Emergency Contact & Medical",
                "الطوارئ والبيانات الطبية",
                "Storing emergency contact and relevant medical information for athlete safety.",
                "vital_interest",
                true,
                14
            ),
        };

        var existingKeys = await context
            .ConsentPurposes.Where(p => p.RegulationProfileId == gdpr.Id)
            .Select(p => p.Key)
            .ToListAsync(ct);

        var toAdd = required
            .Where(r => !existingKeys.Contains(r.Key))
            .Select(r => new ConsentPurpose
            {
                RegulationProfileId = gdpr.Id,
                Key = r.Key,
                Name = r.Name,
                NameAr = r.NameAr,
                Description = r.Description,
                LegalBasis = r.LegalBasis,
                IsRequired = r.IsRequired,
                SortOrder = r.SortOrder,
            })
            .ToList();

        if (toAdd.Count > 0)
        {
            context.ConsentPurposes.AddRange(toAdd);
            await context.SaveChangesAsync(ct);
            logger.LogInformation(
                "Seeded {Count} Sports Operations consent purposes.",
                toAdd.Count
            );
        }
    }
}
