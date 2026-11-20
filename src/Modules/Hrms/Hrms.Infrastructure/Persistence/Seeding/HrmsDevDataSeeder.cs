using Core.Infrastructure.Architecture;
using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hrms.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for HRMS module.
/// Seeds staff members, employment records, qualifications, and department assignments
/// for coaches and sports medical personnel across clubs.
/// </summary>
public class HrmsDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "Hrms";
    public int Order => 90;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("HrmsDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();

        var staffConfigs = new[]
        {
            new
            {
                Id = DevSeedConstants.CoachTarekStaffId,
                TenantId = DevSeedConstants.AhlyTenantId,
                FirstName = "Tarek",
                LastName = "El-Sayed",
                Email = "tarek.sayed@scripe-dev.local",
                JobTitle = "Head Academy Football Coach",
                EmploymentType = "FullTime",
                QualificationTitle = "UEFA Pro Coaching License",
                Institution = "UEFA / Royal Dutch Football Association (KNVB)",
                UnitId = "ORG-AHLY-FOOTBALL-ACADEMY",
            },
            new
            {
                Id = DevSeedConstants.PhysioSarahStaffId,
                TenantId = DevSeedConstants.FalconTenantId,
                FirstName = "Sarah",
                LastName = "Jenkins",
                Email = "sarah.jenkins@scripe-dev.local",
                JobTitle = "Lead Sports Physiotherapist",
                EmploymentType = "FullTime",
                QualificationTitle = "Doctor of Physical Therapy (DPT)",
                Institution = "King's College London - Sports Medicine Institute",
                UnitId = "ORG-FALCON-MED-PERF",
            },
            new
            {
                Id = DevSeedConstants.CoachKarimStaffId,
                TenantId = DevSeedConstants.FalconTenantId,
                FirstName = "Karim",
                LastName = "Bennani",
                Email = "karim.bennani@scripe-dev.local",
                JobTitle = "Senior Racquet & Padel Director",
                EmploymentType = "Contract",
                QualificationTitle = "FIP Master Padel Coach Certification",
                Institution = "International Padel Federation (FIP)",
                UnitId = "ORG-FALCON-RACQUET-DEPT",
            },
            new
            {
                Id = DevSeedConstants.CoachAhmedHassanStaffId,
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                FirstName = "Ahmed",
                LastName = "Hassan",
                Email = "ahmed.hassan@acfc-dev.local",
                JobTitle = "Head First-Team & Academy Football Coach",
                EmploymentType = "FullTime",
                QualificationTitle = "CAF Pro & UEFA A Coaching License",
                Institution = "Confederation of African Football (CAF)",
                UnitId = "ORG-ACFC-FOOTBALL-ACADEMY",
            },
            new
            {
                Id = DevSeedConstants.CoachOmarStaffId,
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                FirstName = "Omar",
                LastName = "Gamal",
                Email = "omar.gamal@acfc-dev.local",
                JobTitle = "U-17 & Youth Football Development Coach",
                EmploymentType = "FullTime",
                QualificationTitle = "CAF A Youth Tactical License",
                Institution = "Egyptian Football Association (EFA)",
                UnitId = "ORG-ACFC-YOUTH-ACADEMY",
            },
            new
            {
                Id = DevSeedConstants.CoachKarimAcfcStaffId,
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                FirstName = "Karim",
                LastName = "Mustafa",
                Email = "karim.mustafa@acfc-dev.local",
                JobTitle = "Padel & Conditioning Performance Coach",
                EmploymentType = "FullTime",
                QualificationTitle = "NSCA Certified Strength & Conditioning Specialist",
                Institution = "National Strength and Conditioning Association (NSCA)",
                UnitId = "ORG-ACFC-PADEL-CONDITIONING",
            },
            new
            {
                Id = DevSeedConstants.CoachTarekAcfcStaffId,
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                FirstName = "Tarek",
                LastName = "El-Ashry",
                Email = "tarek.elashry@acfc-dev.local",
                JobTitle = "Senior Tactical & Set-Piece Coach",
                EmploymentType = "FullTime",
                QualificationTitle = "CAF Pro Coaching Diploma",
                Institution = "Confederation of African Football (CAF)",
                UnitId = "ORG-ACFC-FOOTBALL-ACADEMY",
            },
        };

        foreach (var sc in staffConfigs)
        {
            // 1. Staff Member
            var staff = await context
                .StaffMembers.IgnoreQueryFilters()
                .FirstOrDefaultAsync(s => s.Id == sc.Id, ct);
            if (staff == null)
            {
                staff = new StaffMember
                {
                    Id = sc.Id,
                    TenantId = sc.TenantId,
                    FirstName = sc.FirstName,
                    LastName = sc.LastName,
                    Email = sc.Email,
                    JobTitle = sc.JobTitle,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-12),
                };
                await context.StaffMembers.AddAsync(staff, ct);
                await context.SaveChangesAsync(ct);
            }

            // 2. Employment Record
            var staffIdStr = sc.Id.ToString();
            var empRecord = await context
                .EmploymentRecords.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    e => e.StaffMemberId == staffIdStr && e.TenantId == sc.TenantId,
                    ct
                );
            if (empRecord == null)
            {
                empRecord = new EmploymentRecord
                {
                    Id = Guid.NewGuid(),
                    TenantId = sc.TenantId,
                    StaffMemberId = staffIdStr,
                    EmploymentType = sc.EmploymentType,
                    StartDate = DateTime.UtcNow.AddYears(-2),
                    EndDate = null,
                    CreatedAt = DateTime.UtcNow.AddMonths(-12),
                };
                await context.EmploymentRecords.AddAsync(empRecord, ct);
                await context.SaveChangesAsync(ct);
            }

            // 3. Qualification
            var qualification = await context
                .Qualifications.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    q => q.StaffMemberId == staffIdStr && q.Title == sc.QualificationTitle,
                    ct
                );
            if (qualification == null)
            {
                qualification = new Qualification
                {
                    Id = Guid.NewGuid(),
                    TenantId = sc.TenantId,
                    StaffMemberId = staffIdStr,
                    Title = sc.QualificationTitle,
                    Institution = sc.Institution,
                    AwardedOn = DateTime.UtcNow.AddYears(-3),
                    CreatedAt = DateTime.UtcNow.AddMonths(-12),
                };
                await context.Qualifications.AddAsync(qualification, ct);
                await context.SaveChangesAsync(ct);
            }

            // 4. Staff Assignment
            var assignment = await context
                .StaffAssignments.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    a => a.StaffMemberId == staffIdStr && a.OrganizationUnitId == sc.UnitId,
                    ct
                );
            if (assignment == null)
            {
                assignment = new StaffAssignment
                {
                    Id = Guid.NewGuid(),
                    TenantId = sc.TenantId,
                    StaffMemberId = staffIdStr,
                    OrganizationUnitId = sc.UnitId,
                    AssignmentType = "PrimaryDepartment",
                    ValidFrom = DateTime.UtcNow.AddYears(-2),
                    ValidTo = null,
                    CreatedAt = DateTime.UtcNow.AddMonths(-12),
                };
                await context.StaffAssignments.AddAsync(assignment, ct);
                await context.SaveChangesAsync(ct);
            }

            // 5. Certifications
            var certs =
                sc.Id == DevSeedConstants.CoachTarekStaffId
                || sc.Id == DevSeedConstants.CoachAhmedHassanStaffId
                || sc.Id == DevSeedConstants.CoachOmarStaffId
                || sc.Id == DevSeedConstants.CoachTarekAcfcStaffId
                    ? new[]
                    {
                        new
                        {
                            Name = "CPR & AED First Responder for Sports",
                            Issuer = "Egyptian Red Crescent",
                            Issued = DateTime.UtcNow.AddYears(-1),
                            Expires = (DateTime?)DateTime.UtcNow.AddYears(1),
                        },
                        new
                        {
                            Name = "Safeguarding Children in Athletics",
                            Issuer = "FIFA Guardian Safeguarding",
                            Issued = DateTime.UtcNow.AddYears(-1),
                            Expires = (DateTime?)null,
                        },
                    }
                : sc.Id == DevSeedConstants.PhysioSarahStaffId
                    ? new[]
                    {
                        new
                        {
                            Name = "FIFA Diploma in Football Medicine",
                            Issuer = "FIFA Medical Network",
                            Issued = DateTime.UtcNow.AddYears(-2),
                            Expires = (DateTime?)null,
                        },
                        new
                        {
                            Name = "Dry Needling & Sports Acupuncture Certification",
                            Issuer = "Dry Needling Institute UK",
                            Issued = DateTime.UtcNow.AddYears(-1),
                            Expires = (DateTime?)DateTime.UtcNow.AddYears(2),
                        },
                    }
                : new[]
                {
                    new
                    {
                        Name = "Certified Professional Tennis Instructor",
                        Issuer = "PTR (Professional Tennis Registry)",
                        Issued = DateTime.UtcNow.AddYears(-2),
                        Expires = (DateTime?)null,
                    },
                };

            foreach (var cert in certs)
            {
                if (
                    !await context
                        .Certifications.IgnoreQueryFilters()
                        .AnyAsync(c => c.StaffMemberId == staffIdStr && c.Name == cert.Name, ct)
                )
                {
                    await context.Certifications.AddAsync(
                        new Certification
                        {
                            Id = Guid.NewGuid(),
                            TenantId = sc.TenantId,
                            StaffMemberId = staffIdStr,
                            Name = cert.Name,
                            Issuer = cert.Issuer,
                            IssuedOn = cert.Issued,
                            ExpiresOn = cert.Expires,
                            CreatedAt = DateTime.UtcNow.AddMonths(-10),
                        },
                        ct
                    );
                }
            }

            // 6. Staff Competencies
            var comps =
                sc.Id == DevSeedConstants.CoachTarekStaffId
                || sc.Id == DevSeedConstants.CoachAhmedHassanStaffId
                || sc.Id == DevSeedConstants.CoachOmarStaffId
                || sc.Id == DevSeedConstants.CoachTarekAcfcStaffId
                    ? new[]
                    {
                        ("Tactical Match Analysis", "Expert"),
                        ("Youth Player Development", "Master"),
                    }
                : sc.Id == DevSeedConstants.PhysioSarahStaffId
                    ? new[]
                    {
                        ("ACL Rehabilitation & Return-to-Play", "Expert"),
                        ("Musculoskeletal Ultrasound", "Advanced"),
                    }
                : new[]
                {
                    ("Padel Shot Mechanics & Strategy", "Master"),
                    ("Tournament Organization", "Advanced"),
                };

            foreach (var (compName, level) in comps)
            {
                if (
                    !await context
                        .StaffCompetencies.IgnoreQueryFilters()
                        .AnyAsync(
                            c => c.StaffMemberId == staffIdStr && c.CompetencyName == compName,
                            ct
                        )
                )
                {
                    await context.StaffCompetencies.AddAsync(
                        new StaffCompetency
                        {
                            Id = Guid.NewGuid(),
                            TenantId = sc.TenantId,
                            StaffMemberId = staffIdStr,
                            CompetencyName = compName,
                            Level = level,
                            CreatedAt = DateTime.UtcNow.AddMonths(-10),
                        },
                        ct
                    );
                }
            }

            // 7. Staff Availabilities
            var windows =
                sc.Id == DevSeedConstants.CoachTarekStaffId
                || sc.Id == DevSeedConstants.CoachAhmedHassanStaffId
                || sc.Id == DevSeedConstants.CoachOmarStaffId
                || sc.Id == DevSeedConstants.CoachTarekAcfcStaffId
                    ? new[] { (0, "16:00", "21:00"), (2, "16:00", "21:00"), (4, "16:00", "21:00") }
                : sc.Id == DevSeedConstants.PhysioSarahStaffId
                    ? new[] { (1, "09:00", "17:00"), (3, "09:00", "17:00") }
                : new[] { (1, "15:00", "22:00"), (5, "10:00", "18:00") };

            foreach (var (day, start, end) in windows)
            {
                if (
                    !await context
                        .StaffAvailabilities.IgnoreQueryFilters()
                        .AnyAsync(a => a.StaffMemberId == staffIdStr && a.DayOfWeek == day, ct)
                )
                {
                    await context.StaffAvailabilities.AddAsync(
                        new StaffAvailability
                        {
                            Id = Guid.NewGuid(),
                            TenantId = sc.TenantId,
                            StaffMemberId = staffIdStr,
                            DayOfWeek = day,
                            StartTime = start,
                            EndTime = end,
                            IsAvailable = true,
                            CreatedAt = DateTime.UtcNow.AddMonths(-10),
                        },
                        ct
                    );
                }
            }

            await context.SaveChangesAsync(ct);
        }

        logger.LogInformation("Hrms dev data seeding complete ✅");
    }
}
