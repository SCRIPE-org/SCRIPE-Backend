using Core.Application.Abstractions;
using Core.Infrastructure.Architecture;
using Hrms.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hrms.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for HRMS module.
/// Seeds staff members, Phase-0 baseline records (using encrypted wire IDs),
/// and comprehensive multi-branch UAT scenarios across all 17 HRMS domains.
/// </summary>
public partial class HrmsDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "Hrms";
    public int Order => 90;

    private sealed record StaffSeedConfig(
        Guid Id,
        Guid TenantId,
        string EmployeeCode,
        string FirstName,
        string LastName,
        string Email,
        string Phone,
        string JobTitle,
        string EmploymentType,
        string QualificationTitle,
        string Institution,
        Guid HomeBranchId,
        Guid PrimaryDepartmentId,
        Guid? JobDefinitionId,
        Guid? JobGradeId,
        DateTime HireDate,
        bool IsActive = true,
        DateTime? EndDate = null,
        string? TerminationReason = null,
        DateTime? ProbationStart = null,
        DateTime? ProbationEnd = null,
        string? ProbationOutcome = null
    );

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("HrmsDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<HrmsDbContext>();
        var idEncryption = scope.ServiceProvider.GetService<IIdEncryptionService>();

        var utcToday = DateTime.UtcNow.Date;
        var ahlyHeadCoachJobId = DevSeedConstants.CreateDeterministicGuid(
            DevSeedConstants.AhlyTenantId,
            "jobdef",
            1
        );
        var ahlyCoordJobId = DevSeedConstants.CreateDeterministicGuid(
            DevSeedConstants.AhlyTenantId,
            "jobdef",
            2
        );
        var ahlyPhysioJobId = DevSeedConstants.CreateDeterministicGuid(
            DevSeedConstants.AhlyTenantId,
            "jobdef",
            3
        );
        var ahlyHrSpecJobId = DevSeedConstants.CreateDeterministicGuid(
            DevSeedConstants.AhlyTenantId,
            "jobdef",
            4
        );
        var ahlyFacilityOpsJobId = DevSeedConstants.CreateDeterministicGuid(
            DevSeedConstants.AhlyTenantId,
            "jobdef",
            5
        );

        var ahlyGrade1Id = DevSeedConstants.CreateDeterministicGuid(
            DevSeedConstants.AhlyTenantId,
            "jobgrade",
            1
        );
        var ahlyGrade2Id = DevSeedConstants.CreateDeterministicGuid(
            DevSeedConstants.AhlyTenantId,
            "jobgrade",
            2
        );
        var ahlyGrade3Id = DevSeedConstants.CreateDeterministicGuid(
            DevSeedConstants.AhlyTenantId,
            "jobgrade",
            3
        );
        var ahlyGrade4Id = DevSeedConstants.CreateDeterministicGuid(
            DevSeedConstants.AhlyTenantId,
            "jobgrade",
            4
        );

        var staffConfigs = new List<StaffSeedConfig>
        {
            // ── Al-Ahly SC (Primary Multi-Branch Enterprise UAT Tenant: >= 6 Staff across 2 Branches) ──
            new(
                DevSeedConstants.CoachTarekStaffId,
                DevSeedConstants.AhlyTenantId,
                "EMP-000001",
                "Tarek",
                "El-Sayed",
                "tarek.sayed@scripe-dev.local",
                "+201011223301",
                "Head Academy Football Coach",
                "FullTime",
                "UEFA Pro Coaching License",
                "UEFA / Royal Dutch Football Association (KNVB)",
                DevSeedConstants.AhlyMainBranchId,
                DevSeedConstants.AhlyCoachingDeptId,
                ahlyHeadCoachJobId,
                ahlyGrade4Id,
                utcToday.AddYears(-3)
            ),
            new(
                DevSeedConstants.CreateDeterministicGuid(DevSeedConstants.AhlyTenantId, "staff", 2),
                DevSeedConstants.AhlyTenantId,
                "EMP-000002",
                "Nadia",
                "El-Masry",
                "nadia.elmasry@scripe-dev.local",
                "+201011223302",
                "HR & People Operations Lead",
                "FullTime",
                "SHRM Senior Certified Professional (SHRM-SCP)",
                "Society for Human Resource Management",
                DevSeedConstants.AhlyMainBranchId,
                DevSeedConstants.AhlyFinanceDeptId,
                ahlyHrSpecJobId,
                ahlyGrade3Id,
                utcToday.AddYears(-2)
            ),
            new(
                DevSeedConstants.CreateDeterministicGuid(DevSeedConstants.AhlyTenantId, "staff", 3),
                DevSeedConstants.AhlyTenantId,
                "EMP-000003",
                "Youssef",
                "Mansour",
                "youssef.mansour@scripe-dev.local",
                "+201011223303",
                "Junior Rehabilitation Specialist",
                "FullTime",
                "BSc Sports Physical Therapy",
                "Cairo University",
                DevSeedConstants.AhlyMainBranchId,
                DevSeedConstants.AhlyMedicalDeptId,
                ahlyPhysioJobId,
                ahlyGrade2Id,
                utcToday.AddDays(-35),
                ProbationStart: utcToday.AddDays(-35),
                ProbationEnd: utcToday.AddDays(55),
                ProbationOutcome: "Pending"
            ),
            new(
                DevSeedConstants.CreateDeterministicGuid(DevSeedConstants.AhlyTenantId, "staff", 4),
                DevSeedConstants.AhlyTenantId,
                "EMP-000004",
                "Salma",
                "Abdelrahman",
                "salma.abdelrahman@scripe-dev.local",
                "+201011223304",
                "Youth Academy Coordinator",
                "FullTime",
                "Sports Administration Diploma",
                "AUC School of Continuing Education",
                DevSeedConstants.AhlyMainBranchId,
                DevSeedConstants.AhlyYouthCoachingDeptId,
                ahlyCoordJobId,
                ahlyGrade2Id,
                utcToday.AddDays(14) // PendingStart
            ),
            new(
                DevSeedConstants.CreateDeterministicGuid(DevSeedConstants.AhlyTenantId, "staff", 5),
                DevSeedConstants.AhlyTenantId,
                "EMP-000005",
                "Khaled",
                "Fathy",
                "khaled.fathy@scripe-dev.local",
                "+201011223305",
                "Nasr City Operations Supervisor",
                "FullTime",
                "ISO 41001 Facility Operations Certificate",
                "IFMA International",
                DevSeedConstants.AhlyEastBranchId,
                DevSeedConstants.AhlyOpsDeptId,
                ahlyFacilityOpsJobId,
                ahlyGrade3Id,
                utcToday.AddMonths(-18)
            ),
            new(
                DevSeedConstants.CreateDeterministicGuid(DevSeedConstants.AhlyTenantId, "staff", 6),
                DevSeedConstants.AhlyTenantId,
                "EMP-000006",
                "Mahmoud",
                "Zaki",
                "mahmoud.zaki@scripe-dev.local",
                "+201011223306",
                "Former Nasr City Matchday Coordinator",
                "Contract",
                "FIFA Stadium Operations Certificate",
                "FIFA Academy",
                DevSeedConstants.AhlyEastBranchId,
                DevSeedConstants.AhlyOpsDeptId,
                ahlyFacilityOpsJobId,
                ahlyGrade1Id,
                utcToday.AddYears(-2),
                IsActive: false,
                EndDate: utcToday.AddDays(-20),
                TerminationReason: "EndOfContract"
            ),
            // ── Falcon Club (Tenant isolation + multi-staff EmployeeCode verification) ──
            new(
                DevSeedConstants.PhysioSarahStaffId,
                DevSeedConstants.FalconTenantId,
                "EMP-000001",
                "Sarah",
                "Jenkins",
                "sarah.jenkins@scripe-dev.local",
                "+971501112201",
                "Lead Sports Physiotherapist",
                "FullTime",
                "Doctor of Physical Therapy (DPT)",
                "King's College London - Sports Medicine Institute",
                DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.FalconTenantId,
                    "branch",
                    1
                ),
                DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.FalconTenantId,
                    "dept",
                    1
                ),
                null,
                null,
                utcToday.AddYears(-2)
            ),
            new(
                DevSeedConstants.CoachKarimStaffId,
                DevSeedConstants.FalconTenantId,
                "EMP-000002",
                "Karim",
                "Bennani",
                "karim.bennani@scripe-dev.local",
                "+971501112202",
                "Senior Racquet & Padel Director",
                "Contract",
                "FIP Master Padel Coach Certification",
                "International Padel Federation (FIP)",
                DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.FalconTenantId,
                    "branch",
                    1
                ),
                DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.FalconTenantId,
                    "dept",
                    1
                ),
                null,
                null,
                utcToday.AddYears(-2)
            ),
            // ── Arab Contractors SC (Multi-staff unique EmployeeCode verification) ──
            new(
                DevSeedConstants.CoachAhmedHassanStaffId,
                DevSeedConstants.ArabContractorsTenantId,
                "EMP-000001",
                "Ahmed",
                "Hassan",
                "ahmed.hassan@acfc-dev.local",
                "+201022334401",
                "Head First-Team & Academy Football Coach",
                "FullTime",
                "CAF Pro & UEFA A Coaching License",
                "Confederation of African Football (CAF)",
                DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.ArabContractorsTenantId,
                    "branch",
                    1
                ),
                DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.ArabContractorsTenantId,
                    "dept",
                    1
                ),
                null,
                null,
                utcToday.AddYears(-3)
            ),
            new(
                DevSeedConstants.CoachOmarStaffId,
                DevSeedConstants.ArabContractorsTenantId,
                "EMP-000002",
                "Omar",
                "Gamal",
                "omar.gamal@acfc-dev.local",
                "+201022334402",
                "U-17 & Youth Football Development Coach",
                "FullTime",
                "CAF A Youth Tactical License",
                "Egyptian Football Association (EFA)",
                DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.ArabContractorsTenantId,
                    "branch",
                    1
                ),
                DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.ArabContractorsTenantId,
                    "dept",
                    1
                ),
                null,
                null,
                utcToday.AddYears(-2)
            ),
            new(
                DevSeedConstants.CoachKarimAcfcStaffId,
                DevSeedConstants.ArabContractorsTenantId,
                "EMP-000003",
                "Karim",
                "Mustafa",
                "karim.mustafa@acfc-dev.local",
                "+201022334403",
                "Padel & Conditioning Performance Coach",
                "FullTime",
                "NSCA Certified Strength & Conditioning Specialist",
                "National Strength and Conditioning Association (NSCA)",
                DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.ArabContractorsTenantId,
                    "branch",
                    1
                ),
                DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.ArabContractorsTenantId,
                    "dept",
                    1
                ),
                null,
                null,
                utcToday.AddYears(-1)
            ),
            new(
                DevSeedConstants.CoachTarekAcfcStaffId,
                DevSeedConstants.ArabContractorsTenantId,
                "EMP-000004",
                "Tarek",
                "El-Ashry",
                "tarek.elashry@acfc-dev.local",
                "+201022334404",
                "Senior Tactical & Set-Piece Coach",
                "FullTime",
                "CAF Pro Coaching Diploma",
                "Confederation of African Football (CAF)",
                DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.ArabContractorsTenantId,
                    "branch",
                    1
                ),
                DevSeedConstants.CreateDeterministicGuid(
                    DevSeedConstants.ArabContractorsTenantId,
                    "dept",
                    1
                ),
                null,
                null,
                utcToday.AddYears(-2)
            ),
        };

        var ahlyStaff = new List<StaffMember>();

        foreach (var sc in staffConfigs)
        {
            var fullName = $"{sc.FirstName} {sc.LastName}".Trim();

            var staff = await context
                .StaffMembers.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    s =>
                        s.Id == sc.Id
                        || (s.TenantId == sc.TenantId && s.EmployeeCode == sc.EmployeeCode),
                    ct
                );

            if (staff == null)
            {
                staff = new StaffMember
                {
                    Id = sc.Id,
                    TenantId = sc.TenantId,
                    EmployeeCode = sc.EmployeeCode,
                    FullName = fullName,
                    FirstName = sc.FirstName,
                    LastName = sc.LastName,
                    Email = sc.Email,
                    Phone = sc.Phone,
                    JobTitle = sc.JobTitle,
                    HomeBranchId = sc.HomeBranchId,
                    PrimaryDepartmentId = sc.PrimaryDepartmentId,
                    JobDefinitionId = sc.JobDefinitionId,
                    JobGradeId = sc.JobGradeId,
                    HireDate = sc.HireDate,
                    IsActive = sc.IsActive,
                    EndDate = sc.EndDate,
                    TerminationReason = sc.TerminationReason,
                    ProbationStartDate = sc.ProbationStart,
                    ProbationEndDate = sc.ProbationEnd,
                    ProbationOutcome = sc.ProbationOutcome,
                    CreatedAt = DateTime.UtcNow.AddMonths(-12),
                };
                await context.StaffMembers.AddAsync(staff, ct);
                await context.SaveChangesAsync(ct);
            }
            else
            {
                var updated = false;
                if (string.IsNullOrWhiteSpace(staff.EmployeeCode))
                {
                    staff.EmployeeCode = sc.EmployeeCode;
                    updated = true;
                }
                if (string.IsNullOrWhiteSpace(staff.FullName))
                {
                    staff.FullName = fullName;
                    updated = true;
                }
                if (!staff.HomeBranchId.HasValue)
                {
                    staff.HomeBranchId = sc.HomeBranchId;
                    updated = true;
                }
                if (!staff.PrimaryDepartmentId.HasValue)
                {
                    staff.PrimaryDepartmentId = sc.PrimaryDepartmentId;
                    updated = true;
                }
                if (sc.JobDefinitionId.HasValue && !staff.JobDefinitionId.HasValue)
                {
                    staff.JobDefinitionId = sc.JobDefinitionId;
                    updated = true;
                }
                if (sc.JobGradeId.HasValue && !staff.JobGradeId.HasValue)
                {
                    staff.JobGradeId = sc.JobGradeId;
                    updated = true;
                }
                if (string.IsNullOrWhiteSpace(staff.Phone))
                {
                    staff.Phone = sc.Phone;
                    updated = true;
                }
                if (updated)
                {
                    await context.SaveChangesAsync(ct);
                }
            }

            if (sc.TenantId == DevSeedConstants.AhlyTenantId)
            {
                ahlyStaff.Add(staff);
            }

            // Use encrypted wire IDs for Phase-0 string FK columns (upgrading any legacy raw IDs idempotently)
            var rawStaffIdStr = staff.Id.ToString("D");
            var encryptedStaffIdStr = idEncryption?.Encrypt(staff.Id) ?? rawStaffIdStr;
            var rawUnitIdStr = sc.PrimaryDepartmentId.ToString("D");
            var encryptedUnitIdStr = idEncryption?.Encrypt(sc.PrimaryDepartmentId) ?? rawUnitIdStr;

            // 2. Employment Record
            var empRecord = await context
                .EmploymentRecords.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    e =>
                        e.TenantId == sc.TenantId
                        && (
                            e.StaffMemberId == encryptedStaffIdStr
                            || e.StaffMemberId == rawStaffIdStr
                        ),
                    ct
                );
            if (empRecord == null)
            {
                await context.EmploymentRecords.AddAsync(
                    new EmploymentRecord
                    {
                        Id = Guid.NewGuid(),
                        TenantId = sc.TenantId,
                        StaffMemberId = encryptedStaffIdStr,
                        EmploymentType = sc.EmploymentType,
                        StartDate = sc.HireDate,
                        EndDate = sc.EndDate,
                        CreatedAt = DateTime.UtcNow.AddMonths(-12),
                    },
                    ct
                );
            }

            // 3. Qualification
            var qualification = await context
                .Qualifications.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    q =>
                        q.TenantId == sc.TenantId
                        && (
                            q.StaffMemberId == encryptedStaffIdStr
                            || q.StaffMemberId == rawStaffIdStr
                        )
                        && q.Title == sc.QualificationTitle,
                    ct
                );
            if (qualification == null)
            {
                await context.Qualifications.AddAsync(
                    new Qualification
                    {
                        Id = Guid.NewGuid(),
                        TenantId = sc.TenantId,
                        StaffMemberId = encryptedStaffIdStr,
                        Title = sc.QualificationTitle,
                        Institution = sc.Institution,
                        AwardedOn = DateTime.UtcNow.AddYears(-3),
                        CreatedAt = DateTime.UtcNow.AddMonths(-12),
                    },
                    ct
                );
            }

            // 4. Staff Assignment (Linked to encrypted real OrganizationCore Department ID)
            var assignment = await context
                .StaffAssignments.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    a =>
                        a.TenantId == sc.TenantId
                        && (
                            a.StaffMemberId == encryptedStaffIdStr
                            || a.StaffMemberId == rawStaffIdStr
                        )
                        && a.AssignmentType == "PrimaryDepartment",
                    ct
                );
            if (assignment == null)
            {
                await context.StaffAssignments.AddAsync(
                    new StaffAssignment
                    {
                        Id = Guid.NewGuid(),
                        TenantId = sc.TenantId,
                        StaffMemberId = encryptedStaffIdStr,
                        OrganizationUnitId = encryptedUnitIdStr,
                        AssignmentType = "PrimaryDepartment",
                        ValidFrom = sc.HireDate,
                        ValidTo = sc.EndDate,
                        CreatedAt = DateTime.UtcNow.AddMonths(-12),
                    },
                    ct
                );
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
                        Name = "Sports Facility Safety & Compliance Certificate",
                        Issuer = "SCRIPE Safety Accreditation",
                        Issued = DateTime.UtcNow.AddYears(-1),
                        Expires = (DateTime?)DateTime.UtcNow.AddYears(2),
                    },
                };

            foreach (var cert in certs)
            {
                if (
                    !await context
                        .Certifications.IgnoreQueryFilters()
                        .AnyAsync(
                            c =>
                                c.TenantId == sc.TenantId
                                && (
                                    c.StaffMemberId == encryptedStaffIdStr
                                    || c.StaffMemberId == rawStaffIdStr
                                )
                                && c.Name == cert.Name,
                            ct
                        )
                )
                {
                    await context.Certifications.AddAsync(
                        new Certification
                        {
                            Id = Guid.NewGuid(),
                            TenantId = sc.TenantId,
                            StaffMemberId = encryptedStaffIdStr,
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
                : new[] { ("Operations & Workforce Coordination", "Advanced") };

            foreach (var (compName, level) in comps)
            {
                if (
                    !await context
                        .StaffCompetencies.IgnoreQueryFilters()
                        .AnyAsync(
                            c =>
                                c.TenantId == sc.TenantId
                                && (
                                    c.StaffMemberId == encryptedStaffIdStr
                                    || c.StaffMemberId == rawStaffIdStr
                                )
                                && c.CompetencyName == compName,
                            ct
                        )
                )
                {
                    await context.StaffCompetencies.AddAsync(
                        new StaffCompetency
                        {
                            Id = Guid.NewGuid(),
                            TenantId = sc.TenantId,
                            StaffMemberId = encryptedStaffIdStr,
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
                : new[] { (0, "09:00", "17:00"), (1, "09:00", "17:00"), (2, "09:00", "17:00") };

            foreach (var (day, start, end) in windows)
            {
                if (
                    !await context
                        .StaffAvailabilities.IgnoreQueryFilters()
                        .AnyAsync(
                            a =>
                                a.TenantId == sc.TenantId
                                && (
                                    a.StaffMemberId == encryptedStaffIdStr
                                    || a.StaffMemberId == rawStaffIdStr
                                )
                                && a.DayOfWeek == day,
                            ct
                        )
                )
                {
                    await context.StaffAvailabilities.AddAsync(
                        new StaffAvailability
                        {
                            Id = Guid.NewGuid(),
                            TenantId = sc.TenantId,
                            StaffMemberId = encryptedStaffIdStr,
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

        // 8. Seed all 17 HRMS operational domains + contracting expansion for primary AHLY UAT tenant
        if (ahlyStaff.Count > 0)
        {
            await SeedAhlyOperationalModulesAsync(context, ahlyStaff, logger, ct);
            await SeedAhlyContractingModulesAsync(context, ahlyStaff, logger, ct);
        }

        logger.LogInformation("Hrms dev data seeding complete ✅");
    }
}
