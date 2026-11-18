using System.Text.Json;
using Core.Application.DataExchange;
using Core.Infrastructure.Architecture;
using DataTransfer.Domain.Entities;
using DataTransfer.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DataTransfer.Infrastructure.Persistence.Seeding;

/// <summary>
/// Idempotent development data seeder for the DataTransfer module.
/// Seeds deterministic saved column-mapping presets and a completed initial CRM leads migration job
/// for Al-Ahly SC (<see cref="DevSeedConstants.AhlyTenantId"/>) to support immediate UAT inspection.
/// </summary>
public class DataTransferDevDataSeeder : IModuleDevDataSeeder
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public string ModuleName => "DataTransfer";

    public int Order => 155;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("DataTransferDevDataSeeder");

        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<DataTransferDbContext>();

        var seededAtUtc = new DateTime(2026, 11, 10, 9, 30, 0, DateTimeKind.Utc);
        var leadPresetId = DevSeedConstants.CreateDeterministicGuid(
            DevSeedConstants.AhlyTenantId,
            "datatransfer.preset",
            1
        );
        var contactPresetId = DevSeedConstants.CreateDeterministicGuid(
            DevSeedConstants.AhlyTenantId,
            "datatransfer.preset",
            2
        );
        var initialJobId = DevSeedConstants.CreateDeterministicGuid(
            DevSeedConstants.AhlyTenantId,
            "datatransfer.job",
            1
        );

        var trimRule = new DataExchangeTransformRule(Trim: true);
        var trimLowerRule = new DataExchangeTransformRule(Trim: true, Lowercase: true);

        DataExchangeColumnMapping[] leadMappings =
        [
            new("First Name", "FirstName", trimRule),
            new("Last Name", "LastName", trimRule),
            new("Club Email", "Email", trimLowerRule),
            new("Mobile", "Phone", trimRule),
            new("Organization", "CompanyName", trimRule),
            new("Estimated Value", "EstimatedValue"),
        ];

        DataExchangeColumnMapping[] contactMappings =
        [
            new("Legal Name (EN)", "FullNameEn", trimRule),
            new("Work Email", "Email", trimLowerRule),
            new("Job Title", "JobTitleSnapshot", trimRule),
            new("Department", "DepartmentName", trimRule),
        ];

        var presets = new[]
        {
            new SavedMappingPreset
            {
                Id = leadPresetId,
                TenantId = DevSeedConstants.AhlyTenantId,
                EntityKey = "crm.lead",
                Name = "Al-Ahly Commercial Lead Intake (Default)",
                ImportMode = nameof(DataExchangeImportMode.Upsert),
                MappingJson = JsonSerializer.Serialize(leadMappings, JsonOptions),
                IsDefault = true,
                CreatedAt = seededAtUtc,
                CreatedBy = DevSeedConstants.AhlySuperAdminId,
            },
            new SavedMappingPreset
            {
                Id = contactPresetId,
                TenantId = DevSeedConstants.AhlyTenantId,
                EntityKey = "crm.contact",
                Name = "Sponsor Stakeholder Contacts",
                ImportMode = nameof(DataExchangeImportMode.Upsert),
                MappingJson = JsonSerializer.Serialize(contactMappings, JsonOptions),
                IsDefault = true,
                CreatedAt = seededAtUtc.AddMinutes(5),
                CreatedBy = DevSeedConstants.AhlySuperAdminId,
            },
            new SavedMappingPreset
            {
                Id = DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.ArabContractorsTenantId,
                    "datatransfer.preset",
                    1
                ),
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                EntityKey = "crm.lead",
                Name = "Arab Contractors FC Commercial Lead Intake (Default)",
                ImportMode = nameof(DataExchangeImportMode.Upsert),
                MappingJson = JsonSerializer.Serialize(leadMappings, JsonOptions),
                IsDefault = true,
                CreatedAt = seededAtUtc.AddMinutes(10),
                CreatedBy = DevSeedConstants.ArabContractorsSuperAdminId,
            },
        };

        foreach (var preset in presets)
        {
            var exists = await context
                .MappingPresets.IgnoreQueryFilters()
                .AnyAsync(x => x.Id == preset.Id, ct);

            if (!exists)
            {
                await context.MappingPresets.AddAsync(preset, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        var jobExists = await context
            .Jobs.IgnoreQueryFilters()
            .AnyAsync(x => x.Id == initialJobId, ct);

        if (!jobExists)
        {
            var startedAtUtc = seededAtUtc.AddMinutes(15);
            var completedAtUtc = startedAtUtc.AddSeconds(8);

            var initialJob = new DataTransferJob
            {
                Id = initialJobId,
                TenantId = DevSeedConstants.AhlyTenantId,
                Kind = DataTransferJobKind.Import,
                EntityKey = "crm.lead",
                IsMultiSheet = false,
                ImportMode = nameof(DataExchangeImportMode.Upsert),
                OnboardingMode = nameof(DataExchangeIdentityOnboardingMode.StagedPendingInvite),
                AllowCreateMissingLookups = false,
                FileFormat = "xlsx",
                OriginalFileName = "ahly-initial-leads-migration.xlsx",
                Status = DataTransferJobStatus.Completed,
                TotalRows = 25,
                ValidRows = 25,
                CommittedRows = 25,
                CreatedRows = 22,
                UpdatedRows = 3,
                RejectedRows = 0,
                QuotaResourceType = "CRM.Leads",
                MappingJson = JsonSerializer.Serialize(leadMappings, JsonOptions),
                TimeZoneId = "Africa/Cairo",
                CreatedAt = startedAtUtc,
                CreatedBy = DevSeedConstants.AhlySuperAdminId,
                StartedAtUtc = startedAtUtc,
                CompletedAtUtc = completedAtUtc,
                ExpiresAtUtc = completedAtUtc.AddHours(24),
            };

            await context.Jobs.AddAsync(initialJob, ct);
            await context.SaveChangesAsync(ct);
        }

        logger.LogInformation("DataTransfer dev data seeding complete ✅");
    }
}
