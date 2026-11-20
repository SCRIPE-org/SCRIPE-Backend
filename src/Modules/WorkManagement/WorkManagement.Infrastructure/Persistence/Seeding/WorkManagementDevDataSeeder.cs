using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WorkManagement.Domain.Entities;
using WorkManagement.Domain.Enums;

namespace WorkManagement.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for WorkManagement module.
/// Seeds maintenance, operational, and facility work items across clubs.
/// </summary>
public class WorkManagementDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "WorkManagement";
    public int Order => 100;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("WorkManagementDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<WorkManagementDbContext>();

        var taskConfigs = new[]
        {
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                Title = "FIFA Natural Turf Aeration & Reseeding",
                Description = "Seasonal pitch preservation, root aeration, and laser leveling for pitch 1",
                Priority = WorkItemPriority.High,
                Status = WorkItemStatus.InProgress,
                DueAt = DateTime.UtcNow.AddDays(3),
                OwnerType = "venue.resource",
                OwnerId = DevSeedConstants.AhlyMainFacilityId,
                AssigneeId = DevSeedConstants.AhlySuperAdminId,
                CompletedAt = (DateTime?)null,
            },
            new
            {
                TenantId = DevSeedConstants.FalconTenantId,
                Title = "Panoramic Padel Glass Inspection & Torque Check",
                Description = "Inspect panoramic tempered glass fixings, net tension, and LED floodlight alignment",
                Priority = WorkItemPriority.Critical,
                Status = WorkItemStatus.Todo,
                DueAt = DateTime.UtcNow.AddDays(1),
                OwnerType = "venue.resource",
                OwnerId = DevSeedConstants.FalconRacquetFacilityId,
                AssigneeId = DevSeedConstants.FalconSuperAdminId,
                CompletedAt = (DateTime?)null,
            },
            new
            {
                TenantId = DevSeedConstants.ApexTenantId,
                Title = "Olympic 50m Pool Chlorination & Filter Backwash",
                Description = "Water quality testing, pH balancing, and automated chemical dosing verification",
                Priority = WorkItemPriority.Normal,
                Status = WorkItemStatus.Done,
                DueAt = DateTime.UtcNow.AddDays(-1),
                OwnerType = "venue.resource",
                OwnerId = DevSeedConstants.ApexAquaticsFacilityId,
                AssigneeId = DevSeedConstants.ApexSuperAdminId,
                CompletedAt = (DateTime?)DateTime.UtcNow.AddHours(-14),
            },
            new
            {
                TenantId = DevSeedConstants.CityTenantId,
                Title = "Under-soil Heating Diagnostic & Match Readiness Check",
                Description = "Inspect pitch heating loops and ground sensors prior to weekend fixtures",
                Priority = WorkItemPriority.High,
                Status = WorkItemStatus.InProgress,
                DueAt = DateTime.UtcNow.AddDays(2),
                OwnerType = "venue.resource",
                OwnerId = DevSeedConstants.CityPitchFacilityId,
                AssigneeId = DevSeedConstants.CitySuperAdminId,
                CompletedAt = (DateTime?)null,
            },
            new
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                Title = "Perimeter Fencing & Goalpost Safety Audit",
                Description = "Inspect perimeter barriers and goalpost anchors for grassroots tournament",
                Priority = WorkItemPriority.Normal,
                Status = WorkItemStatus.Todo,
                DueAt = DateTime.UtcNow.AddDays(5),
                OwnerType = "venue.resource",
                OwnerId = DevSeedConstants.CommunityHubFacilityId,
                AssigneeId = DevSeedConstants.CommunitySuperAdminId,
                CompletedAt = (DateTime?)null,
            },
            new
            {
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                Title = "Othman Ahmed Othman Stadium Turf & Floodlight Calibration",
                Description = "Pre-match FIFA pitch laser-leveling, turf aeration, and 1500-lux stadium floodlight calibration",
                Priority = WorkItemPriority.High,
                Status = WorkItemStatus.InProgress,
                DueAt = DateTime.UtcNow.AddDays(2),
                OwnerType = "venue.resource",
                OwnerId = DevSeedConstants.ArabContractorsStadiumFacilityId,
                AssigneeId = DevSeedConstants.ArabContractorsSuperAdminId,
                CompletedAt = (DateTime?)null,
            },
        };

        foreach (var tc in taskConfigs)
        {
            var existing = await context
                .WorkItems.IgnoreQueryFilters()
                .FirstOrDefaultAsync(w => w.TenantId == tc.TenantId && w.Title == tc.Title, ct);
            if (existing == null)
            {
                var workItem = new WorkItem
                {
                    Id = Guid.NewGuid(),
                    TenantId = tc.TenantId,
                    Title = tc.Title,
                    Description = tc.Description,
                    Priority = tc.Priority,
                    Status = tc.Status,
                    DueAt = tc.DueAt,
                    OwnerEntityTypeKey = tc.OwnerType,
                    OwnerEntityId = tc.OwnerId,
                    AssignedToId = tc.AssigneeId,
                    CompletedAt = tc.CompletedAt,
                    CreatedAt = DateTime.UtcNow.AddDays(-5),
                };
                await context.WorkItems.AddAsync(workItem, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        var crmFollowUpWorkItemId = DevSeedConstants.CreateDeterministicGuid(
            DevSeedConstants.AhlyTenantId,
            "CrmFollowUpWorkItem",
            1
        );
        var crmOpp2Id = DevSeedConstants.CreateDeterministicGuid(
            DevSeedConstants.AhlyTenantId,
            "CrmOpportunity",
            2
        );
        var existingCrmFollowUp = await context
            .WorkItems.IgnoreQueryFilters()
            .FirstOrDefaultAsync(w => w.Id == crmFollowUpWorkItemId, ct);
        if (existingCrmFollowUp == null)
        {
            await context.WorkItems.AddAsync(
                new WorkItem
                {
                    Id = crmFollowUpWorkItemId,
                    TenantId = DevSeedConstants.AhlyTenantId,
                    Title = "Send updated cloud deployment specification",
                    Description =
                        "Technical team requested final architecture diagram before formal sign-off.",
                    Priority = WorkItemPriority.Normal,
                    Status = WorkItemStatus.Todo,
                    DueAt = DateTime.UtcNow.AddDays(2),
                    OwnerEntityTypeKey = "crm.opportunity",
                    OwnerEntityId = crmOpp2Id,
                    AssignedToId = DevSeedConstants.AhlyCrmSalesRepAdminId,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddHours(-12),
                },
                ct
            );
            await context.SaveChangesAsync(ct);
        }

        logger.LogInformation("WorkManagement dev data seeding complete ✅");
    }
}
