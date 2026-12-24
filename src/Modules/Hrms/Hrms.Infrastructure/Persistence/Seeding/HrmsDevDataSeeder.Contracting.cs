using Core.Infrastructure.Architecture;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Hrms.Infrastructure.Persistence.Seeding;

public partial class HrmsDevDataSeeder
{
    private static async Task SeedAhlyContractingModulesAsync(
        HrmsDbContext context,
        List<StaffMember> ahlyStaff,
        ILogger logger,
        CancellationToken ct
    )
    {
        var tenantId = DevSeedConstants.AhlyTenantId;
        var pm = ahlyStaff.FirstOrDefault();
        var worker = ahlyStaff.Skip(1).FirstOrDefault() ?? pm;
        if (pm is null) return;

        // 1. Contracting Projects (idempotent by TenantId + Code)
        var p1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "contracting-project", 1);
        var p2Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "contracting-project", 2);
        if (!await context.HrmsProjects.IgnoreQueryFilters().AnyAsync(p => p.TenantId == tenantId && p.Code == "PRJ-CAIRO-01", ct))
        {
            await context.HrmsProjects.AddRangeAsync(
                [
                    new HrmsProject
                    {
                        Id = p1Id,
                        TenantId = tenantId,
                        Code = "PRJ-CAIRO-01",
                        Name = "New Capital Commercial Tower",
                        NameAr = "برج العاصمة الإدارية التجاري",
                        Description = "Turnkey structural and MEP contracting works.",
                        ClientName = "Misr Urban Developments",
                        ContractReference = "CTR-2026-104",
                        Status = HrmsProjectStatus.Active,
                        BranchId = DevSeedConstants.AhlyMainBranchId,
                        ProjectManagerStaffId = pm.Id,
                        StartDate = new DateOnly(2026, 1, 15),
                        PlannedEndDate = new DateOnly(2027, 6, 30),
                        BudgetAmount = 45_000_000m,
                        Currency = "EGP",
                    },
                    new HrmsProject
                    {
                        Id = p2Id,
                        TenantId = tenantId,
                        Code = "PRJ-ALEX-02",
                        Name = "Alexandria Logistics Hub",
                        NameAr = "مركز الإسكندرية اللوجستي",
                        Description = "Steel warehouse and civil infrastructure.",
                        ClientName = "Delta Logistics SAE",
                        ContractReference = "CTR-2026-219",
                        Status = HrmsProjectStatus.Active,
                        BranchId = DevSeedConstants.AhlyMainBranchId,
                        ProjectManagerStaffId = pm.Id,
                        StartDate = new DateOnly(2026, 3, 1),
                        PlannedEndDate = new DateOnly(2027, 12, 31),
                        BudgetAmount = 28_000_000m,
                        Currency = "EGP",
                    },
                ],
                ct
            );
            await context.SaveChangesAsync(ct);
        }
        else
        {
            var existingP1 = await context.HrmsProjects.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.TenantId == tenantId && p.Code == "PRJ-CAIRO-01", ct);
            if (existingP1 is not null) p1Id = existingP1.Id;
            var existingP2 = await context.HrmsProjects.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.TenantId == tenantId && p.Code == "PRJ-ALEX-02", ct);
            if (existingP2 is not null) p2Id = existingP2.Id;
        }

        // 2. Construction Sites with GPS Geofences
        var s1Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "construction-site", 1);
        var s2Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "construction-site", 2);
        if (!await context.ConstructionSites.IgnoreQueryFilters().AnyAsync(s => s.TenantId == tenantId && s.Code == "SITE-NC-A", ct))
        {
            await context.ConstructionSites.AddRangeAsync(
                [
                    new ConstructionSite
                    {
                        Id = s1Id,
                        TenantId = tenantId,
                        ProjectId = p1Id,
                        Code = "SITE-NC-A",
                        Name = "New Capital Plot A (Geofenced)",
                        NameAr = "موقع العاصمة الإدارية - قطعة أ",
                        Address = "Central Business District, New Administrative Capital",
                        City = "Cairo",
                        BranchId = DevSeedConstants.AhlyMainBranchId,
                        SiteSupervisorStaffId = pm.Id,
                        Status = ConstructionSiteStatus.Active,
                        Latitude = 30.013056m,
                        Longitude = 31.491318m,
                        GeofenceRadiusMeters = 250,
                        RequireGeofenceCheck = true,
                        TimeZone = "Africa/Cairo",
                    },
                    new ConstructionSite
                    {
                        Id = s2Id,
                        TenantId = tenantId,
                        ProjectId = p2Id,
                        Code = "SITE-ALX-B",
                        Name = "Borg El-Arab Site B",
                        NameAr = "موقع برج العرب - ب",
                        Address = "Industrial Zone 4, Borg El-Arab",
                        City = "Alexandria",
                        BranchId = DevSeedConstants.AhlyMainBranchId,
                        SiteSupervisorStaffId = pm.Id,
                        Status = ConstructionSiteStatus.Active,
                        Latitude = 30.916700m,
                        Longitude = 29.696400m,
                        GeofenceRadiusMeters = 300,
                        RequireGeofenceCheck = true,
                        TimeZone = "Africa/Cairo",
                    },
                ],
                ct
            );
            await context.SaveChangesAsync(ct);
        }

        // 3. Project Staff Assignments
        if (!await context.ProjectStaffAssignments.IgnoreQueryFilters().AnyAsync(a => a.TenantId == tenantId && a.ProjectId == p1Id, ct))
        {
            await context.ProjectStaffAssignments.AddRangeAsync(
                [
                    new ProjectStaffAssignment
                    {
                        Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "proj-assign", 1),
                        TenantId = tenantId,
                        ProjectId = p1Id,
                        ConstructionSiteId = s1Id,
                        StaffMemberId = pm.Id,
                        RoleOnProject = "Project Manager",
                        AllocationPercentage = 60m,
                        EffectiveFrom = new DateOnly(2026, 1, 15),
                        IsPrimary = true,
                        IsActive = true,
                    },
                    new ProjectStaffAssignment
                    {
                        Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "proj-assign", 2),
                        TenantId = tenantId,
                        ProjectId = p2Id,
                        ConstructionSiteId = s2Id,
                        StaffMemberId = pm.Id,
                        RoleOnProject = "Project Director",
                        AllocationPercentage = 40m,
                        EffectiveFrom = new DateOnly(2026, 3, 1),
                        IsPrimary = false,
                        IsActive = true,
                    },
                ],
                ct
            );
            await context.SaveChangesAsync(ct);
        }

        // 4. Sample Employee Advance, Penalty & Custody (idempotent by number)
        if (!await context.EmployeeAdvances.IgnoreQueryFilters().AnyAsync(a => a.TenantId == tenantId && a.AdvanceNumber == "ADV-2026-0001", ct) && worker is not null)
        {
            await context.EmployeeAdvances.AddAsync(
                new EmployeeAdvance
                {
                    Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "emp-advance", 1),
                    TenantId = tenantId,
                    AdvanceNumber = "ADV-2026-0001",
                    StaffMemberId = worker.Id,
                    PrincipalAmount = 6_000m,
                    Currency = "EGP",
                    InstallmentCount = 3,
                    InstallmentAmount = 2_000m,
                    RemainingBalance = 6_000m,
                    FirstDeductionYear = 2027,
                    FirstDeductionMonth = 1,
                    Reason = "Field mobilization personal advance",
                    Status = EmployeeAdvanceStatus.Submitted,
                },
                ct
            );
        }

        if (!await context.EmployeePenalties.IgnoreQueryFilters().AnyAsync(p => p.TenantId == tenantId && p.PenaltyNumber == "PEN-2026-0001", ct) && worker is not null)
        {
            await context.EmployeePenalties.AddAsync(
                new EmployeePenalty
                {
                    Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "emp-penalty", 1),
                    TenantId = tenantId,
                    PenaltyNumber = "PEN-2026-0001",
                    StaffMemberId = worker.Id,
                    IncidentDate = new DateOnly(2026, 12, 10),
                    PenaltyType = EmployeePenaltyType.FixedAmount,
                    DaysDeducted = 0.5m,
                    Amount = 250m,
                    Currency = "EGP",
                    Reason = "Missing PPE helmet inspection at Site A",
                    PolicyReference = "HSE-POL-04",
                    ApplyYear = 2027,
                    ApplyMonth = 1,
                    Status = EmployeePenaltyStatus.Draft,
                },
                ct
            );
        }

        if (!await context.EmployeeCustody.IgnoreQueryFilters().AnyAsync(c => c.TenantId == tenantId && c.CustodyNumber == "CST-2026-0001", ct))
        {
            await context.EmployeeCustody.AddAsync(
                new EmployeeCustody
                {
                    Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "emp-custody", 1),
                    TenantId = tenantId,
                    CustodyNumber = "CST-2026-0001",
                    StaffMemberId = pm.Id,
                    ProjectId = p1Id,
                    ConstructionSiteId = s1Id,
                    AssetCategory = "Survey Equipment",
                    AssetName = "Leica Laser Distance Meter",
                    AssetCode = "EQ-SRV-104",
                    SerialNumber = "LC-2026-8841",
                    EstimatedValue = 18_500m,
                    Currency = "EGP",
                    IssuedDate = new DateOnly(2026, 11, 1),
                    ConditionAtIssue = "New",
                    Status = EmployeeCustodyStatus.Issued,
                },
                ct
            );
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation("AHLY contracting expansion demo data seeded/verified idempotently ✅");
    }
}
