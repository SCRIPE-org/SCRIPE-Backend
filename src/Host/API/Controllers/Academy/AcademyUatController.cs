using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Asp.Versioning;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using API.Seeding;
using Academy.Infrastructure.Persistence;
using OrganizationCore.Infrastructure.Persistence;
using SportsCore.Infrastructure.Persistence;
using PartyKernel.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence;

namespace API.Controllers;

/// <summary>
/// Dedicated non-production controller to verify and manage the SCRIPE Academy UAT environment.
/// Fail-closed: Only accessible in Development, Testing, or UAT environments to SYSTEM_SUPER_ADMIN.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/academy/admin/uat")]
[BelongsToModule("Academy")]
[Authorize(Roles = "SYSTEM_SUPER_ADMIN")]
public sealed class AcademyUatController : ControllerBase
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IHostEnvironment _environment;

    public AcademyUatController(IServiceProvider serviceProvider, IHostEnvironment environment)
    {
        _serviceProvider = serviceProvider;
        _environment = environment;
    }

    private bool IsNonProdEnvironment() =>
        _environment.IsDevelopment() ||
        _environment.EnvironmentName.Equals("Testing", StringComparison.OrdinalIgnoreCase) ||
        _environment.EnvironmentName.Equals("UAT", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Returns the live provisioning status and verification diagnostics of the UAT environment.
    /// </summary>
    [HttpGet("status")]
    public async Task<IActionResult> GetStatus(CancellationToken ct)
    {
        if (!IsNonProdEnvironment())
        {
            return NotFound();
        }

        using var scope = _serviceProvider.CreateScope();
        var idCtx = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var orgCtx = scope.ServiceProvider.GetRequiredService<OrganizationCoreDbContext>();
        var sportsCtx = scope.ServiceProvider.GetRequiredService<SportsCoreDbContext>();
        var partyCtx = scope.ServiceProvider.GetRequiredService<PartyKernelDbContext>();
        var academyCtx = scope.ServiceProvider.GetRequiredService<AcademyDbContext>();

        var tenant = await idCtx.Tenants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Id == AcademyUatEnvironmentProvisioner.UatTenantId, ct);

        var personas = await idCtx.Admins.IgnoreQueryFilters()
            .Where(a => a.TenantId == AcademyUatEnvironmentProvisioner.UatTenantId)
            .Select(a => new { a.Username, a.Email, a.IsActive })
            .ToListAsync(ct);

        var branches = await orgCtx.Branches.IgnoreQueryFilters()
            .Where(b => b.TenantId == AcademyUatEnvironmentProvisioner.UatTenantId)
            .Select(b => new { b.Id, b.Name })
            .ToListAsync(ct);

        var sports = await sportsCtx.Sports.AsNoTracking()
            .Where(s => s.Code == "FOOTBALL" || s.Code == "SWIMMING")
            .Select(s => new { s.Id, s.Code, s.NameEn })
            .ToListAsync(ct);

        var coachProfiles = await sportsCtx.CoachSportProfiles.IgnoreQueryFilters()
            .Where(c => c.TenantId == AcademyUatEnvironmentProvisioner.UatTenantId)
            .Select(c => new { c.StaffMemberId, c.LicenseNumber, c.LicenseExpiryDate, c.QualificationLevel })
            .ToListAsync(ct);

        var parties = await partyCtx.Parties.IgnoreQueryFilters()
            .Where(p => p.TenantId == AcademyUatEnvironmentProvisioner.UatTenantId)
            .Select(p => new { p.Id, p.DisplayName, p.Type })
            .ToListAsync(ct);

        var offerings = await academyCtx.Offerings.IgnoreQueryFilters()
            .Where(o => o.TenantId == AcademyUatEnvironmentProvisioner.UatTenantId)
            .Select(o => new { o.Id, o.NameEn, o.MaxCapacity, o.EnrolledCount, o.Status })
            .ToListAsync(ct);

        var groups = await academyCtx.TrainingGroups.IgnoreQueryFilters()
            .Where(g => g.TenantId == AcademyUatEnvironmentProvisioner.UatTenantId)
            .Select(g => new { g.Id, g.NameEn, g.MaxCapacity, g.ActiveMemberCount, g.Status })
            .ToListAsync(ct);

        var athletes = await academyCtx.Athletes.IgnoreQueryFilters()
            .Where(a => a.TenantId == AcademyUatEnvironmentProvisioner.UatTenantId)
            .Select(a => new { a.Id, a.FirstNameEn, a.LastNameEn, a.GuardianPartyId })
            .ToListAsync(ct);

        return Ok(new
        {
            Status = tenant != null ? "PROVISIONED" : "NOT_PROVISIONED",
            Tenant = tenant != null ? new { tenant.Id, tenant.Code, tenant.Name, tenant.CountryCode, tenant.TimeZone } : null,
            PersonasCount = personas.Count,
            Personas = personas,
            BranchesCount = branches.Count,
            Branches = branches,
            Sports = sports,
            CoachQualificationsCount = coachProfiles.Count,
            CoachQualifications = coachProfiles,
            PartiesCount = parties.Count,
            AthletesCount = athletes.Count,
            Athletes = athletes,
            OfferingsCount = offerings.Count,
            Offerings = offerings,
            TrainingGroupsCount = groups.Count,
            TrainingGroups = groups
        });
    }

    /// <summary>
    /// Diagnostics for UAT permissions and personas.
    /// </summary>
    [HttpGet("diagnostics")]
    public async Task<IActionResult> GetDiagnostics(CancellationToken ct)
    {
        if (!IsNonProdEnvironment())
        {
            return NotFound();
        }

        using var scope = _serviceProvider.CreateScope();
        var idCtx = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var cache = scope.ServiceProvider.GetRequiredService<Core.Application.Abstractions.IAdminPermissionCache>();

        var academyPermsInDb = await idCtx.Permissions.AsNoTracking()
            .Where(p => p.Resource.StartsWith("academy"))
            .Select(p => $"{p.Resource}.{p.Action}")
            .ToListAsync(ct);

        var tenantAdmin = await idCtx.Admins.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.TenantId == AcademyUatEnvironmentProvisioner.UatTenantId && a.Username == "uat.tenantadmin", ct);

        var rolesOfAdmin = tenantAdmin != null
            ? await idCtx.AdminRoles.IgnoreQueryFilters()
                .Where(ar => ar.AdminId == tenantAdmin.Id)
                .Select(ar => new { ar.Role.Code, ar.Role.NameEn })
                .ToListAsync(ct)
            : null;

        var cachedPerms = tenantAdmin != null ? await cache.GetPermissionsAsync(tenantAdmin.Id, ct) : null;

        return Ok(new
        {
            AcademyPermissionsInDbCount = academyPermsInDb.Count,
            AcademyPermissionsInDb = academyPermsInDb,
            TenantAdminId = tenantAdmin?.Id,
            TenantAdminRoles = rolesOfAdmin,
            CachedPermissionsCount = cachedPerms?.Count ?? 0,
            HasOverviewPerm = cachedPerms?.Contains("academy-overview.view") ?? false,
            HasGroupsPerm = cachedPerms?.Contains("academy-groups.view") ?? false,
            CachedPermissions = cachedPerms
        });
    }

    /// <summary>
    /// Explicitly triggers or refreshes the UAT environment fixtures.
    /// </summary>
    [HttpPost("provision")]
    public async Task<IActionResult> Provision(CancellationToken ct)
    {
        if (!IsNonProdEnvironment())
        {
            return NotFound();
        }

        await AcademyUatEnvironmentProvisioner.ProvisionAsync(_serviceProvider, ct);
        return Ok(new { Message = "UAT Environment provisioned successfully." });
    }
}
