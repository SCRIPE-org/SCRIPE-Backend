using Core.Infrastructure.Architecture;
using Media.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Media.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for Media module.
/// Seeds media folders, files, and media assets linked across clubs, HRMS staff, and athlete compliance.
/// </summary>
public class MediaDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "Media";
    public int Order => 140;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("MediaDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<MediaDbContext>();

        // ── 1. Media Folders ──
        var ahlySubfolderId = Guid.Parse("11111111-0000-meda-0000-222222222222");
        var cityFolderId = Guid.Parse("22222222-0000-meda-0000-111111111111");

        var folders = new[]
        {
            new
            {
                Id = DevSeedConstants.AhlyDocsFolderId,
                TenantId = DevSeedConstants.AhlyTenantId,
                Name = "Ahly Club Documents & Assets",
                ParentFolderId = (Guid?)null
            },
            new
            {
                Id = ahlySubfolderId,
                TenantId = DevSeedConstants.AhlyTenantId,
                Name = "Contracts & Player Profiles",
                ParentFolderId = (Guid?)DevSeedConstants.AhlyDocsFolderId
            },
            new
            {
                Id = DevSeedConstants.FalconDocsFolderId,
                TenantId = DevSeedConstants.FalconTenantId,
                Name = "Falcon Padel & Tennis Media",
                ParentFolderId = (Guid?)null
            },
            new
            {
                Id = cityFolderId,
                TenantId = DevSeedConstants.CityTenantId,
                Name = "City FC Match Analysis & Media",
                ParentFolderId = (Guid?)null
            }
        };

        foreach (var f in folders)
        {
            var existing = await context.MediaFolders.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == f.Id, ct);
            if (existing == null)
            {
                var folder = new MediaFolder
                {
                    Id = f.Id,
                    TenantId = f.TenantId,
                    Name = f.Name,
                    ParentFolderId = f.ParentFolderId,
                    CreatedAt = DateTime.UtcNow.AddDays(-10)
                };
                await context.MediaFolders.AddAsync(folder, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // ── 2. Media Files ──
        var files = new[]
        {
            new
            {
                Id = Guid.Parse("11111111-0001-meda-0000-000000000001"),
                TenantId = (Guid?)DevSeedConstants.AhlyTenantId,
                FolderId = (Guid?)DevSeedConstants.AhlyDocsFolderId,
                Name = "Ahly Club Official Crest",
                FileName = "ahly_crest_2026.png",
                ContentType = "image/png",
                Size = 245760L,
                StoragePath = "tenants/ahly/branding/crest.png",
                PublicUrl = "https://cdn.scripe.io/tenants/ahly/branding/crest.png",
                OwnerEntityTypeKey = (string?)null,
                OwnerEntityId = (Guid?)null
            },
            new
            {
                Id = Guid.Parse("11111111-0001-meda-0000-000000000002"),
                TenantId = (Guid?)DevSeedConstants.AhlyTenantId,
                FolderId = (Guid?)ahlySubfolderId,
                Name = "Coach Tarek Employment Contract",
                FileName = "tarek_contract_2026.pdf",
                ContentType = "application/pdf",
                Size = 1048576L,
                StoragePath = "tenants/ahly/staff/tarek_contract.pdf",
                PublicUrl = "https://cdn.scripe.io/tenants/ahly/staff/tarek_contract.pdf",
                OwnerEntityTypeKey = (string?)"hrms.staff-member",
                OwnerEntityId = (Guid?)DevSeedConstants.CoachTarekStaffId
            },
            new
            {
                Id = Guid.Parse("11111111-0001-meda-0000-000000000003"),
                TenantId = (Guid?)DevSeedConstants.AhlyTenantId,
                FolderId = (Guid?)DevSeedConstants.AhlyDocsFolderId,
                Name = "Omar Farouk Youth Medical Clearance",
                FileName = "omar_medical_2026.pdf",
                ContentType = "application/pdf",
                Size = 524288L,
                StoragePath = "tenants/ahly/athletes/omar_medical.pdf",
                PublicUrl = "https://cdn.scripe.io/tenants/ahly/athletes/omar_medical.pdf",
                OwnerEntityTypeKey = (string?)"compliance.consent",
                OwnerEntityId = (Guid?)DevSeedConstants.AthleteOmarPartyId
            },
            new
            {
                Id = Guid.Parse("33333333-0001-meda-0000-000000000001"),
                TenantId = (Guid?)DevSeedConstants.FalconTenantId,
                FolderId = (Guid?)DevSeedConstants.FalconDocsFolderId,
                Name = "Falcon Padel Court 1 Architectural Schematic",
                FileName = "padel_court_schematic.dwg",
                ContentType = "application/octet-stream",
                Size = 4194304L,
                StoragePath = "tenants/falcon/facilities/padel_schematic.dwg",
                PublicUrl = "https://cdn.scripe.io/tenants/falcon/facilities/padel_schematic.dwg",
                OwnerEntityTypeKey = (string?)"venue.facility",
                OwnerEntityId = (Guid?)DevSeedConstants.FalconRacquetFacilityId
            }
        };

        foreach (var mf in files)
        {
            var existing = await context.MediaFiles.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == mf.Id, ct);
            if (existing == null)
            {
                var file = new MediaFile
                {
                    Id = mf.Id,
                    TenantId = mf.TenantId,
                    FolderId = mf.FolderId,
                    Name = mf.Name,
                    FileName = mf.FileName,
                    ContentType = mf.ContentType,
                    Size = mf.Size,
                    StoragePath = mf.StoragePath,
                    PublicUrl = mf.PublicUrl,
                    OwnerEntityTypeKey = mf.OwnerEntityTypeKey,
                    OwnerEntityId = mf.OwnerEntityId,
                    CreatedAt = DateTime.UtcNow.AddDays(-8)
                };
                await context.MediaFiles.AddAsync(file, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // ── 3. Medias Collection ──
        var mediasConfigs = new[]
        {
            new
            {
                Id = Guid.Parse("11111111-0002-meda-0000-000000000001"),
                TenantId = (Guid?)DevSeedConstants.AhlyTenantId,
                Name = "Ahly 2026 Season Launch Assets",
                Description = "Brand guidelines, logos, vector crests and kickoff presentation kits"
            },
            new
            {
                Id = Guid.Parse("33333333-0002-meda-0000-000000000001"),
                TenantId = (Guid?)DevSeedConstants.FalconTenantId,
                Name = "Falcon Racquet Club Padel Open Media Kit",
                Description = "Promotional graphics, court schedules, and sponsor asset packs"
            }
        };

        foreach (var mc in mediasConfigs)
        {
            var existing = await context.Medias.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == mc.Id, ct);
            if (existing == null)
            {
                var medias = new Medias
                {
                    Id = mc.Id,
                    TenantId = mc.TenantId,
                    Name = mc.Name,
                    Description = mc.Description,
                    CreatedAt = DateTime.UtcNow.AddDays(-7)
                };
                await context.Medias.AddAsync(medias, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // ── 4. Media Access Grants ──
        var grants = new[]
        {
            new
            {
                Id = Guid.Parse("11111111-0003-meda-0000-000000000001"),
                MediaFileId = Guid.Parse("11111111-0001-meda-0000-000000000003"), // Omar Medical Clearance
                TenantId = DevSeedConstants.AhlyTenantId,
                GrantedToUserId = DevSeedConstants.CoachTarekStaffId,
                ExpiresAt = (DateTime?)DateTime.UtcNow.AddMonths(6)
            },
            new
            {
                Id = Guid.Parse("11111111-0003-meda-0000-000000000002"),
                MediaFileId = Guid.Parse("11111111-0001-meda-0000-000000000002"), // Tarek Employment Contract
                TenantId = DevSeedConstants.AhlyTenantId,
                GrantedToUserId = DevSeedConstants.AhlySuperAdminId,
                ExpiresAt = (DateTime?)DateTime.UtcNow.AddYears(1)
            }
        };

        foreach (var g in grants)
        {
            var existing = await context.MediaAccessGrants.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == g.Id, ct);
            if (existing == null)
            {
                var grant = new MediaAccessGrant
                {
                    Id = g.Id,
                    MediaFileId = g.MediaFileId,
                    TenantId = g.TenantId,
                    GrantedToUserId = g.GrantedToUserId,
                    ExpiresAt = g.ExpiresAt,
                    CreatedAt = DateTime.UtcNow.AddDays(-7)
                };
                await context.MediaAccessGrants.AddAsync(grant, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        logger.LogInformation("Media dev data seeding complete ✅");
    }
}
