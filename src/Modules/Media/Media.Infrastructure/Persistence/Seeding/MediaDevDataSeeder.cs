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
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("MediaDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<MediaDbContext>();

        // ── 1. Media Folders ──
        var rootFolders = new[]
        {
            new
            {
                Id = DevSeedConstants.AhlyDocsFolderId,
                TenantId = DevSeedConstants.AhlyTenantId,
                Name = "Ahly Club Documents & Assets",
            },
            new
            {
                Id = DevSeedConstants.FalconDocsFolderId,
                TenantId = DevSeedConstants.FalconTenantId,
                Name = "Falcon Padel & Tennis Media",
            },
            new
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.CityTenantId,
                Name = "City FC Match Analysis & Media",
            },
            new
            {
                Id = DevSeedConstants.ArabContractorsDocsFolderId,
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                Name = "Arab Contractors FC Official Documents & Branding",
            },
        };

        foreach (var f in rootFolders)
        {
            var existing = await context
                .MediaFolders.IgnoreQueryFilters()
                .FirstOrDefaultAsync(x => x.TenantId == f.TenantId && x.Name == f.Name, ct);
            if (existing == null)
            {
                var folder = new MediaFolder
                {
                    Id = f.Id,
                    TenantId = f.TenantId,
                    Name = f.Name,
                    ParentFolderId = null,
                    CreatedAt = DateTime.UtcNow.AddDays(-10),
                };
                await context.MediaFolders.AddAsync(folder, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        var ahlyDocsFolder = await context
            .MediaFolders.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                x =>
                    x.TenantId == DevSeedConstants.AhlyTenantId
                    && x.Name == "Ahly Club Documents & Assets",
                ct
            );
        if (ahlyDocsFolder != null)
        {
            var existingSub = await context
                .MediaFolders.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    x =>
                        x.TenantId == DevSeedConstants.AhlyTenantId
                        && x.Name == "Contracts & Player Profiles",
                    ct
                );
            if (existingSub == null)
            {
                var subFolder = new MediaFolder
                {
                    Id = Guid.NewGuid(),
                    TenantId = DevSeedConstants.AhlyTenantId,
                    Name = "Contracts & Player Profiles",
                    ParentFolderId = ahlyDocsFolder.Id,
                    CreatedAt = DateTime.UtcNow.AddDays(-10),
                };
                await context.MediaFolders.AddAsync(subFolder, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        var contractsSubFolder = await context
            .MediaFolders.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                x =>
                    x.TenantId == DevSeedConstants.AhlyTenantId
                    && x.Name == "Contracts & Player Profiles",
                ct
            );

        // ── 2. Media Files ──
        var files = new[]
        {
            new
            {
                TenantId = (Guid?)DevSeedConstants.AhlyTenantId,
                FolderId = ahlyDocsFolder?.Id,
                Name = "Ahly Club Official Crest",
                FileName = "ahly_crest_2026.png",
                ContentType = "image/png",
                Size = 245760L,
                StoragePath = "tenants/ahly/branding/crest.png",
                PublicUrl = "https://cdn.scripe.io/tenants/ahly/branding/crest.png",
                OwnerEntityTypeKey = (string?)null,
                OwnerEntityId = (Guid?)null,
            },
            new
            {
                TenantId = (Guid?)DevSeedConstants.AhlyTenantId,
                FolderId = contractsSubFolder?.Id,
                Name = "Coach Tarek Employment Contract",
                FileName = "tarek_contract_2026.pdf",
                ContentType = "application/pdf",
                Size = 1048576L,
                StoragePath = "tenants/ahly/staff/tarek_contract.pdf",
                PublicUrl = "https://cdn.scripe.io/tenants/ahly/staff/tarek_contract.pdf",
                OwnerEntityTypeKey = (string?)"hrms.staff-member",
                OwnerEntityId = (Guid?)DevSeedConstants.CoachTarekStaffId,
            },
            new
            {
                TenantId = (Guid?)DevSeedConstants.AhlyTenantId,
                FolderId = ahlyDocsFolder?.Id,
                Name = "Omar Farouk Youth Medical Clearance",
                FileName = "omar_medical_2026.pdf",
                ContentType = "application/pdf",
                Size = 524288L,
                StoragePath = "tenants/ahly/athletes/omar_medical.pdf",
                PublicUrl = "https://cdn.scripe.io/tenants/ahly/athletes/omar_medical.pdf",
                OwnerEntityTypeKey = (string?)"compliance.consent",
                OwnerEntityId = (Guid?)DevSeedConstants.AthleteOmarContactId,
            },
            new
            {
                TenantId = (Guid?)DevSeedConstants.FalconTenantId,
                FolderId = (Guid?)DevSeedConstants.FalconDocsFolderId,
                Name = "Falcon Padel Court 1 Architectural Schematic",
                FileName = "padel_court_schematic.dwg",
                ContentType = "application/octet-stream",
                Size = 4194304L,
                StoragePath = "tenants/falcon/facilities/padel_schematic.dwg",
                PublicUrl = "https://cdn.scripe.io/tenants/falcon/facilities/padel_schematic.dwg",
                OwnerEntityTypeKey = (string?)"venue.facility",
                OwnerEntityId = (Guid?)DevSeedConstants.FalconRacquetFacilityId,
            },
            new
            {
                TenantId = (Guid?)DevSeedConstants.ArabContractorsTenantId,
                FolderId = (Guid?)DevSeedConstants.ArabContractorsDocsFolderId,
                Name = "Arab Contractors FC Official Crest (نادي المقاولون العرب)",
                FileName = "acfc_official_crest.png",
                ContentType = "image/png",
                Size = 198420L,
                StoragePath = "tenants/acfc/branding/crest.png",
                PublicUrl = "https://encrypted-tbn0.gstatic.com/images?q=tbn:ANd9GcTKNO2YJAHPQRSoUjwD_gpvhZvFJ4FKF9YmVC480jvRuA&s=10",
                OwnerEntityTypeKey = (string?)null,
                OwnerEntityId = (Guid?)null,
            },
        };

        foreach (var mf in files)
        {
            var existing = await context
                .MediaFiles.IgnoreQueryFilters()
                .FirstOrDefaultAsync(x => x.StoragePath == mf.StoragePath, ct);
            if (existing == null)
            {
                var file = new MediaFile
                {
                    Id = Guid.NewGuid(),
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
                    CreatedAt = DateTime.UtcNow.AddDays(-8),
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
                TenantId = (Guid?)DevSeedConstants.AhlyTenantId,
                Name = "Ahly 2026 Season Launch Assets",
                Description = "Brand guidelines, logos, vector crests and kickoff presentation kits",
            },
            new
            {
                TenantId = (Guid?)DevSeedConstants.FalconTenantId,
                Name = "Falcon Racquet Club Padel Open Media Kit",
                Description = "Promotional graphics, court schedules, and sponsor asset packs",
            },
            new
            {
                TenantId = (Guid?)DevSeedConstants.ArabContractorsTenantId,
                Name = "Arab Contractors FC Official Branding & Media Kit",
                Description = "Official club crest, Othman Ahmed Othman Stadium visual assets, and academy media pack",
            },
        };

        foreach (var mc in mediasConfigs)
        {
            var existing = await context
                .Medias.IgnoreQueryFilters()
                .FirstOrDefaultAsync(x => x.TenantId == mc.TenantId && x.Name == mc.Name, ct);
            if (existing == null)
            {
                var medias = new Medias
                {
                    Id = Guid.NewGuid(),
                    TenantId = mc.TenantId,
                    Name = mc.Name,
                    Description = mc.Description,
                    CreatedAt = DateTime.UtcNow.AddDays(-7),
                };
                await context.Medias.AddAsync(medias, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // ── 4. Media Access Grants ──
        var omarMedicalFile = await context
            .MediaFiles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                x => x.StoragePath == "tenants/ahly/athletes/omar_medical.pdf",
                ct
            );
        var tarekContractFile = await context
            .MediaFiles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.StoragePath == "tenants/ahly/staff/tarek_contract.pdf", ct);

        if (omarMedicalFile != null && tarekContractFile != null)
        {
            var grants = new[]
            {
                new
                {
                    MediaFileId = omarMedicalFile.Id,
                    TenantId = DevSeedConstants.AhlyTenantId,
                    GrantedToUserId = DevSeedConstants.CoachTarekStaffId,
                    ExpiresAt = (DateTime?)DateTime.UtcNow.AddMonths(6),
                },
                new
                {
                    MediaFileId = tarekContractFile.Id,
                    TenantId = DevSeedConstants.AhlyTenantId,
                    GrantedToUserId = DevSeedConstants.AhlySuperAdminId,
                    ExpiresAt = (DateTime?)DateTime.UtcNow.AddYears(1),
                },
            };

            foreach (var g in grants)
            {
                var existing = await context
                    .MediaAccessGrants.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(
                        x =>
                            x.MediaFileId == g.MediaFileId
                            && x.GrantedToUserId == g.GrantedToUserId,
                        ct
                    );
                if (existing == null)
                {
                    var grant = new MediaAccessGrant
                    {
                        Id = Guid.NewGuid(),
                        MediaFileId = g.MediaFileId,
                        TenantId = g.TenantId,
                        GrantedToUserId = g.GrantedToUserId,
                        ExpiresAt = g.ExpiresAt,
                        CreatedAt = DateTime.UtcNow.AddDays(-7),
                    };
                    await context.MediaAccessGrants.AddAsync(grant, ct);
                    await context.SaveChangesAsync(ct);
                }
            }
        }

        logger.LogInformation("Media dev data seeding complete ✅");
    }
}
