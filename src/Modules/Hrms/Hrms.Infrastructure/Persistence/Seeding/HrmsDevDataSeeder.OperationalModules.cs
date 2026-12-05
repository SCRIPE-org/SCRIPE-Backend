using Core.Infrastructure.Architecture;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Hrms.Infrastructure.Persistence.Seeding;

public partial class HrmsDevDataSeeder
{
    private static async Task SeedAhlyOperationalModulesAsync(
        HrmsDbContext context,
        IReadOnlyList<StaffMember> ahlyStaff,
        ILogger logger,
        CancellationToken ct
    )
    {
        var tenantId = DevSeedConstants.AhlyTenantId;
        var utcToday = DateTime.UtcNow.Date;
        var todayOnly = DateOnly.FromDateTime(utcToday);
        var byCode = ahlyStaff.ToDictionary(s => s.EmployeeCode, StringComparer.OrdinalIgnoreCase);
        var tarek = byCode["EMP-000001"];
        var nadia = byCode["EMP-000002"];
        var youssef = byCode["EMP-000003"];
        var salma = byCode["EMP-000004"];
        var khaled = byCode["EMP-000005"];
        var mahmoud = byCode["EMP-000006"];

        // 1. Job Grades (G1-G4)
        var gradeSpecs = new[]
        {
            (Idx: 1, Code: "G1", Label: "Grade 1 — Coordinator & Support", Sort: 1),
            (Idx: 2, Code: "G2", Label: "Grade 2 — Specialist & Medical", Sort: 2),
            (Idx: 3, Code: "G3", Label: "Grade 3 — Lead & Operations Supervisor", Sort: 3),
            (Idx: 4, Code: "G4", Label: "Grade 4 — Head Coach & Department Director", Sort: 4),
        };
        foreach (var g in gradeSpecs)
        {
            var id = DevSeedConstants.CreateDeterministicGuid(tenantId, "jobgrade", g.Idx);
            if (
                !await context
                    .JobGrades.IgnoreQueryFilters()
                    .AnyAsync(x => x.Id == id || (x.TenantId == tenantId && x.Code == g.Code), ct)
            )
            {
                await context.JobGrades.AddAsync(
                    new JobGrade
                    {
                        Id = id,
                        TenantId = tenantId,
                        Code = g.Code,
                        Label = g.Label,
                        Description = $"{g.Label} salary band and seniority tier",
                        SortOrder = g.Sort,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-6),
                    },
                    ct
                );
            }
        }

        // 2. Job Definitions (5 Positions)
        var jobSpecs = new[]
        {
            (
                Idx: 1,
                Code: "HEAD-COACH",
                Title: "Head Academy Coach",
                Desc: "Leads academy technical curriculum and matchday preparation."
            ),
            (
                Idx: 2,
                Code: "ACADEMY-COORD",
                Title: "Youth Academy Coordinator",
                Desc: "Coordinates athlete registrations, parent comms, and camp rosters."
            ),
            (
                Idx: 3,
                Code: "SPORT-PHYSIO",
                Title: "Sports Physiotherapist",
                Desc: "Manages injury rehabilitation, return-to-play assessments, and player load."
            ),
            (
                Idx: 4,
                Code: "HR-SPEC",
                Title: "HR & People Operations Lead",
                Desc: "Administers contracts, attendance governance, leaves, and payroll coordination."
            ),
            (
                Idx: 5,
                Code: "FACILITY-OPS",
                Title: "Branch Operations Supervisor",
                Desc: "Supervises branch facility shifts, matchday operations, and ground staff."
            ),
        };
        var jobHeadCoachId = DevSeedConstants.CreateDeterministicGuid(tenantId, "jobdef", 1);
        var jobCoordId = DevSeedConstants.CreateDeterministicGuid(tenantId, "jobdef", 2);
        var jobPhysioId = DevSeedConstants.CreateDeterministicGuid(tenantId, "jobdef", 3);
        foreach (var j in jobSpecs)
        {
            var id = DevSeedConstants.CreateDeterministicGuid(tenantId, "jobdef", j.Idx);
            if (
                !await context
                    .JobDefinitions.IgnoreQueryFilters()
                    .AnyAsync(x => x.Id == id || (x.TenantId == tenantId && x.Code == j.Code), ct)
            )
            {
                await context.JobDefinitions.AddAsync(
                    new JobDefinition
                    {
                        Id = id,
                        TenantId = tenantId,
                        Code = j.Code,
                        Title = j.Title,
                        Description = j.Desc,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-6),
                    },
                    ct
                );
            }
        }

        // 3. Shift Templates (3) & Work Schedules (2 + 7 Days each)
        var shiftMorningId = DevSeedConstants.CreateDeterministicGuid(tenantId, "shifttpl", 1);
        var shiftEveningId = DevSeedConstants.CreateDeterministicGuid(tenantId, "shifttpl", 2);
        var shiftMatchdayId = DevSeedConstants.CreateDeterministicGuid(tenantId, "shifttpl", 3);
        var shiftSpecs = new[]
        {
            (
                Id: shiftMorningId,
                Code: "MORNING",
                Name: "Morning Operations Shift",
                Start: new TimeSpan(8, 0, 0),
                End: new TimeSpan(16, 0, 0),
                Hours: 7.5m
            ),
            (
                Id: shiftEveningId,
                Code: "EVENING",
                Name: "Evening Coaching Shift",
                Start: new TimeSpan(15, 0, 0),
                End: new TimeSpan(23, 0, 0),
                Hours: 7.5m
            ),
            (
                Id: shiftMatchdayId,
                Code: "MATCHDAY",
                Name: "Matchday Field Rotation",
                Start: new TimeSpan(10, 0, 0),
                End: new TimeSpan(18, 0, 0),
                Hours: 7.5m
            ),
        };
        foreach (var s in shiftSpecs)
        {
            if (
                !await context
                    .ShiftTemplates.IgnoreQueryFilters()
                    .AnyAsync(x => x.Id == s.Id || (x.TenantId == tenantId && x.Code == s.Code), ct)
            )
            {
                await context.ShiftTemplates.AddAsync(
                    new ShiftTemplate
                    {
                        Id = s.Id,
                        TenantId = tenantId,
                        Name = s.Name,
                        Code = s.Code,
                        Description = $"{s.Name} ({s.Start:hh\\:mm}–{s.End:hh\\:mm})",
                        StartTime = s.Start,
                        EndTime = s.End,
                        IsOvernight = false,
                        BreakMinutes = 30,
                        DurationHours = s.Hours,
                        GraceLateMinutes = 15,
                        GraceEarlyDepartureMinutes = 10,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-5),
                    },
                    ct
                );
            }
        }

        var schedStdId = DevSeedConstants.CreateDeterministicGuid(tenantId, "worksched", 1);
        var schedCoachId = DevSeedConstants.CreateDeterministicGuid(tenantId, "worksched", 2);
        var schedSpecs = new[]
        {
            (
                Id: schedStdId,
                Code: "STD-SUN-THU",
                Name: "Standard Club Week (Sun–Thu)",
                WeeklyHours: 40m,
                WorkingDays: new HashSet<DayOfWeek>
                {
                    DayOfWeek.Sunday,
                    DayOfWeek.Monday,
                    DayOfWeek.Tuesday,
                    DayOfWeek.Wednesday,
                    DayOfWeek.Thursday,
                }
            ),
            (
                Id: schedCoachId,
                Code: "COACH-TUE-SAT",
                Name: "Academy Pitch Week (Tue–Sat)",
                WeeklyHours: 40m,
                WorkingDays: new HashSet<DayOfWeek>
                {
                    DayOfWeek.Tuesday,
                    DayOfWeek.Wednesday,
                    DayOfWeek.Thursday,
                    DayOfWeek.Friday,
                    DayOfWeek.Saturday,
                }
            ),
        };
        foreach (var ws in schedSpecs)
        {
            if (
                !await context
                    .WorkSchedules.IgnoreQueryFilters()
                    .AnyAsync(
                        x => x.Id == ws.Id || (x.TenantId == tenantId && x.Code == ws.Code),
                        ct
                    )
            )
            {
                var schedule = new WorkSchedule
                {
                    Id = ws.Id,
                    TenantId = tenantId,
                    Name = ws.Name,
                    Code = ws.Code,
                    Description = $"{ws.Name} standard weekly timetable",
                    WeeklyHours = ws.WeeklyHours,
                    GraceLateMinutes = 15,
                    GraceEarlyDepartureMinutes = 10,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddMonths(-5),
                };
                foreach (DayOfWeek dow in Enum.GetValues<DayOfWeek>())
                {
                    var isWork = ws.WorkingDays.Contains(dow);
                    schedule.Days.Add(
                        new WorkScheduleDay
                        {
                            Id = DevSeedConstants.CreateDeterministicGuid(
                                tenantId,
                                $"wsday-{ws.Code}",
                                (int)dow + 1
                            ),
                            TenantId = tenantId,
                            WorkScheduleId = ws.Id,
                            DayOfWeek = dow,
                            IsWorkingDay = isWork,
                            StartTime = isWork ? new TimeSpan(9, 0, 0) : null,
                            EndTime = isWork ? new TimeSpan(17, 0, 0) : null,
                            BreakMinutes = isWork ? 30 : 0,
                            ExpectedHours = isWork ? 8m : 0m,
                            IsActive = true,
                        }
                    );
                }
                await context.WorkSchedules.AddAsync(schedule, ct);
            }
        }
        await context.SaveChangesAsync(ct);

        // Schedule & Shift Assignments
        var schedAssignSpecs = new[]
        {
            (Idx: 1, StaffId: tarek.Id, SchedId: schedCoachId),
            (Idx: 2, StaffId: nadia.Id, SchedId: schedStdId),
            (Idx: 3, StaffId: youssef.Id, SchedId: schedStdId),
            (Idx: 4, StaffId: khaled.Id, SchedId: schedCoachId),
        };
        foreach (var sa in schedAssignSpecs)
        {
            var id = DevSeedConstants.CreateDeterministicGuid(tenantId, "staffsched", sa.Idx);
            if (
                !await context
                    .StaffScheduleAssignments.IgnoreQueryFilters()
                    .AnyAsync(x => x.Id == id, ct)
            )
            {
                await context.StaffScheduleAssignments.AddAsync(
                    new StaffScheduleAssignment
                    {
                        Id = id,
                        TenantId = tenantId,
                        StaffMemberId = sa.StaffId,
                        WorkScheduleId = sa.SchedId,
                        EffectiveStartDate = todayOnly.AddMonths(-3),
                        IsPrimary = true,
                        IsActive = true,
                    },
                    ct
                );
            }
        }

        var shiftAssignId = DevSeedConstants.CreateDeterministicGuid(tenantId, "staffshift", 1);
        if (
            !await context
                .StaffShiftAssignments.IgnoreQueryFilters()
                .AnyAsync(x => x.Id == shiftAssignId, ct)
        )
        {
            await context.StaffShiftAssignments.AddAsync(
                new StaffShiftAssignment
                {
                    Id = shiftAssignId,
                    TenantId = tenantId,
                    StaffMemberId = tarek.Id,
                    ShiftTemplateId = shiftEveningId,
                    Date = todayOnly,
                    IsActive = true,
                },
                ct
            );
        }

        // 4. Contracts, Lifecycle History, Personal Records & Documents
        var contractActiveId = DevSeedConstants.CreateDeterministicGuid(tenantId, "contract", 1);
        var contractExpiringId = DevSeedConstants.CreateDeterministicGuid(tenantId, "contract", 2);
        var contractProbationId = DevSeedConstants.CreateDeterministicGuid(tenantId, "contract", 3);
        var contractEndedId = DevSeedConstants.CreateDeterministicGuid(tenantId, "contract", 4);
        var contracts = new[]
        {
            new EmploymentContract
            {
                Id = contractActiveId,
                TenantId = tenantId,
                StaffMemberId = tarek.Id,
                ContractNumber = "CNT-AHLY-2025-001",
                ContractType = EmploymentContractType.IndefiniteTerm,
                Status = EmploymentContractStatus.Active,
                StartDate = utcToday.AddYears(-2),
                EndDate = null,
                SignedDate = utcToday.AddYears(-2),
                JobTitle = tarek.JobTitle,
                JobGradeId = tarek.JobGradeId,
                LegalEmployerName = "Al-Ahly Sporting Club SAE",
                WorkingHoursPerWeek = 40m,
                NoticePeriodDays = 60,
                BaseSalary = 28000m,
                Currency = "EGP",
                Notes = "Senior coaching indefinite contract",
            },
            new EmploymentContract
            {
                Id = contractExpiringId,
                TenantId = tenantId,
                StaffMemberId = khaled.Id,
                ContractNumber = "CNT-AHLY-2025-002",
                ContractType = EmploymentContractType.FixedTerm,
                Status = EmploymentContractStatus.Active,
                StartDate = utcToday.AddMonths(-11),
                EndDate = utcToday.AddDays(25), // Expiring <= 60 days for Attention Pulse!
                SignedDate = utcToday.AddMonths(-11),
                JobTitle = khaled.JobTitle,
                JobGradeId = khaled.JobGradeId,
                LegalEmployerName = "Al-Ahly Sporting Club SAE",
                WorkingHoursPerWeek = 40m,
                NoticePeriodDays = 30,
                BaseSalary = 19500m,
                Currency = "EGP",
                Notes = "Nasr City branch fixed-term renewal due within 30 days",
            },
            new EmploymentContract
            {
                Id = contractProbationId,
                TenantId = tenantId,
                StaffMemberId = youssef.Id,
                ContractNumber = "CNT-AHLY-2026-003",
                ContractType = EmploymentContractType.Probationary,
                Status = EmploymentContractStatus.Active,
                StartDate = utcToday.AddDays(-35),
                EndDate = utcToday.AddMonths(11),
                SignedDate = utcToday.AddDays(-36),
                JobTitle = youssef.JobTitle,
                JobGradeId = youssef.JobGradeId,
                LegalEmployerName = "Al-Ahly Sporting Club SAE",
                WorkingHoursPerWeek = 40m,
                NoticePeriodDays = 15,
                BaseSalary = 12000m,
                Currency = "EGP",
                Notes = "90-day medical probation period",
            },
            new EmploymentContract
            {
                Id = contractEndedId,
                TenantId = tenantId,
                StaffMemberId = mahmoud.Id,
                ContractNumber = "CNT-AHLY-2024-004",
                ContractType = EmploymentContractType.FixedTerm,
                Status = EmploymentContractStatus.Expired,
                StartDate = utcToday.AddYears(-1),
                EndDate = utcToday.AddDays(-20),
                SignedDate = utcToday.AddYears(-1),
                JobTitle = mahmoud.JobTitle,
                JobGradeId = mahmoud.JobGradeId,
                LegalEmployerName = "Al-Ahly Sporting Club SAE",
                WorkingHoursPerWeek = 36m,
                NoticePeriodDays = 30,
                BaseSalary = 11000m,
                Currency = "EGP",
                Notes = "Completed matchday operations term",
            },
        };
        foreach (var c in contracts)
        {
            if (
                !await context
                    .EmploymentContracts.IgnoreQueryFilters()
                    .AnyAsync(
                        x =>
                            x.Id == c.Id
                            || (x.TenantId == tenantId && x.ContractNumber == c.ContractNumber),
                        ct
                    )
            )
            {
                await context.EmploymentContracts.AddAsync(c, ct);
            }
        }

        // Lifecycle history events
        var lifecycleSpecs = new[]
        {
            (
                Idx: 1,
                StaffId: tarek.Id,
                Type: "Hire",
                DaysAgo: 365,
                Reason: "Appointed Head Academy Coach at Gezira Main Campus"
            ),
            (
                Idx: 2,
                StaffId: youssef.Id,
                Type: "ProbationStarted",
                DaysAgo: 35,
                Reason: "Started 90-day clinical physiotherapy probation"
            ),
            (
                Idx: 3,
                StaffId: mahmoud.Id,
                Type: "Terminate",
                DaysAgo: 20,
                Reason: "Fixed-term matchday contract ended on schedule"
            ),
        };
        foreach (var lc in lifecycleSpecs)
        {
            var id = DevSeedConstants.CreateDeterministicGuid(tenantId, "lifecycle", lc.Idx);
            if (
                !await context
                    .EmploymentLifecycleChanges.IgnoreQueryFilters()
                    .AnyAsync(x => x.Id == id, ct)
            )
            {
                await context.EmploymentLifecycleChanges.AddAsync(
                    new EmploymentLifecycleChange
                    {
                        Id = id,
                        TenantId = tenantId,
                        StaffMemberId = lc.StaffId,
                        ChangeType = lc.Type,
                        EffectiveDate = utcToday.AddDays(-lc.DaysAgo),
                        Reason = lc.Reason,
                        NewHomeBranchId = DevSeedConstants.AhlyMainBranchId,
                    },
                    ct
                );
            }
        }

        // Personal records + confidential/public documents
        var personalId = DevSeedConstants.CreateDeterministicGuid(tenantId, "personalrec", 1);
        if (
            !await context
                .StaffPersonalRecords.IgnoreQueryFilters()
                .AnyAsync(
                    x =>
                        x.Id == personalId
                        || (x.TenantId == tenantId && x.StaffMemberId == tarek.Id),
                    ct
                )
        )
        {
            await context.StaffPersonalRecords.AddAsync(
                new StaffPersonalRecord
                {
                    Id = personalId,
                    TenantId = tenantId,
                    StaffMemberId = tarek.Id,
                    DateOfBirth = new DateTime(1986, 4, 15, 0, 0, 0, DateTimeKind.Utc),
                    Gender = "Male",
                    Nationality = "Egyptian",
                    MaritalStatus = "Married",
                    MilitaryStatus = MilitaryStatus.Completed,
                    NationalId = "28604150101234",
                    SocialInsuranceNumber = "SI-1986-445102",
                    EmergencyContactName = "Heba El-Sayed",
                    EmergencyContactRelationship = "Spouse",
                    EmergencyContactPhone = "+201099887766",
                    DependentsCount = 2,
                    BankName = "National Bank of Egypt",
                    Iban = "EG380019000500000000263180002",
                },
                ct
            );
        }

        var docSpecs = new[]
        {
            (
                Idx: 1,
                Title: "National ID Card Copy (Confidential)",
                Type: StaffDocumentType.NationalId,
                FileName: "tarek-national-id.pdf",
                Confidential: true
            ),
            (
                Idx: 2,
                Title: "Signed Employment Agreement",
                Type: StaffDocumentType.Contract,
                FileName: "tarek-contract-2025.pdf",
                Confidential: false
            ),
            (
                Idx: 3,
                Title: "Annual Medical Clearance",
                Type: StaffDocumentType.MedicalFitness,
                FileName: "tarek-medical-clearance.pdf",
                Confidential: true
            ),
        };
        foreach (var d in docSpecs)
        {
            var id = DevSeedConstants.CreateDeterministicGuid(tenantId, "staffdoc", d.Idx);
            if (!await context.StaffDocuments.IgnoreQueryFilters().AnyAsync(x => x.Id == id, ct))
            {
                await context.StaffDocuments.AddAsync(
                    new StaffDocument
                    {
                        Id = id,
                        TenantId = tenantId,
                        StaffMemberId = tarek.Id,
                        DocumentType = d.Type,
                        Title = d.Title,
                        DocumentMediaId = $"seed-hrms-doc-{d.Idx}",
                        FileName = d.FileName,
                        FileSize = 148200,
                        MimeType = "application/pdf",
                        IssueDate = utcToday.AddMonths(-6),
                        IsConfidential = d.Confidential,
                    },
                    ct
                );
            }
        }

        // 5. Attendance Records (Present, Late, Overtime, Incomplete, Absent) + Correction
        var dayYesterday = todayOnly.AddDays(-1);
        var dayTwoAgo = todayOnly.AddDays(-2);
        var dayThreeAgo = todayOnly.AddDays(-3);
        var attSpecs = new[]
        {
            new AttendanceRecord
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "attendance", 1),
                TenantId = tenantId,
                StaffMemberId = tarek.Id,
                Date = todayOnly,
                CheckInTime = new DateTimeOffset(utcToday.AddHours(7), TimeSpan.Zero),
                CheckOutTime = new DateTimeOffset(utcToday.AddHours(15), TimeSpan.Zero),
                TotalWorkedHours = 8m,
                Source = AttendanceSource.Manual,
                Status = AttendanceStatus.Present,
                WorkScheduleId = schedCoachId,
                Timezone = "Africa/Cairo",
                Notes = "Morning academy session completed on time",
            },
            new AttendanceRecord
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "attendance", 2),
                TenantId = tenantId,
                StaffMemberId = nadia.Id,
                Date = dayYesterday,
                CheckInTime = new DateTimeOffset(
                    utcToday.AddDays(-1).AddHours(7).AddMinutes(25),
                    TimeSpan.Zero
                ),
                CheckOutTime = new DateTimeOffset(
                    utcToday.AddDays(-1).AddHours(15).AddMinutes(25),
                    TimeSpan.Zero
                ),
                TotalWorkedHours = 8m,
                LateMinutes = 25,
                IsLateExceedingGrace = true,
                Source = AttendanceSource.Import,
                Status = AttendanceStatus.Present,
                WorkScheduleId = schedStdId,
                Timezone = "Africa/Cairo",
                Notes = "Checked in 25 mins past grace window",
            },
            new AttendanceRecord
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "attendance", 3),
                TenantId = tenantId,
                StaffMemberId = khaled.Id,
                Date = dayYesterday,
                CheckInTime = new DateTimeOffset(utcToday.AddDays(-1).AddHours(6), TimeSpan.Zero),
                CheckOutTime = new DateTimeOffset(utcToday.AddDays(-1).AddHours(16), TimeSpan.Zero),
                TotalWorkedHours = 10m,
                RecordedOvertimeMinutes = 120,
                ApprovedOvertimeMinutes = 120,
                IsOvertimeApproved = true,
                OvertimeApprovedByUserId = DevSeedConstants.AhlySuperAdminId,
                OvertimeApprovedAt = DateTimeOffset.UtcNow.AddHours(-6),
                Source = AttendanceSource.Import,
                Status = AttendanceStatus.Present,
                WorkScheduleId = schedCoachId,
                Timezone = "Africa/Cairo",
                Notes = "Nasr City evening floodlight inspection overtime",
            },
            new AttendanceRecord
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "attendance", 4),
                TenantId = tenantId,
                StaffMemberId = youssef.Id,
                Date = dayTwoAgo,
                CheckInTime = new DateTimeOffset(utcToday.AddDays(-2).AddHours(7), TimeSpan.Zero),
                CheckOutTime = null,
                TotalWorkedHours = 0m,
                Source = AttendanceSource.Import,
                Status = AttendanceStatus.Incomplete,
                WorkScheduleId = schedStdId,
                Timezone = "Africa/Cairo",
                Notes = "Missing exit punch at clinic gate",
            },
            new AttendanceRecord
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "attendance", 5),
                TenantId = tenantId,
                StaffMemberId = khaled.Id,
                Date = dayThreeAgo,
                TotalWorkedHours = 0m,
                IsConfirmedAbsence = true,
                ConfirmedAbsenceReason = "Unexcused shift no-show reviewed by branch manager",
                Source = AttendanceSource.System,
                Status = AttendanceStatus.Absent,
                WorkScheduleId = schedCoachId,
                Timezone = "Africa/Cairo",
            },
        };
        foreach (var att in attSpecs)
        {
            if (
                !await context
                    .AttendanceRecords.IgnoreQueryFilters()
                    .AnyAsync(
                        x =>
                            x.Id == att.Id
                            || (
                                x.TenantId == tenantId
                                && x.StaffMemberId == att.StaffMemberId
                                && x.Date == att.Date
                            ),
                        ct
                    )
            )
            {
                await context.AttendanceRecords.AddAsync(att, ct);
            }
        }
        await context.SaveChangesAsync(ct);

        var corrId = DevSeedConstants.CreateDeterministicGuid(tenantId, "attcorr", 1);
        if (
            !await context
                .AttendanceRecordCorrections.IgnoreQueryFilters()
                .AnyAsync(x => x.Id == corrId, ct)
        )
        {
            await context.AttendanceRecordCorrections.AddAsync(
                new AttendanceRecordCorrection
                {
                    Id = corrId,
                    TenantId = tenantId,
                    AttendanceRecordId = attSpecs[0].Id,
                    PreviousCheckInTime = attSpecs[0].CheckInTime,
                    PreviousCheckOutTime = attSpecs[0].CheckOutTime,
                    NewCheckInTime = attSpecs[0].CheckInTime,
                    NewCheckOutTime = attSpecs[0].CheckOutTime,
                    PreviousWorkedHours = 7.75m,
                    NewWorkedHours = 8m,
                    Reason = "Verified biometric turnstile sync delay",
                    CorrectedByUserId = DevSeedConstants.AhlySuperAdminId,
                    CorrectedByUserName = "ahlyadmin",
                },
                ct
            );
        }

        // 6. Leaves (4 Types, 2 Holidays, Balances + >=2 NULL-IdempotencyKey Movements, Pending/Approved/Rejected Requests)
        var leaveAnnualId = DevSeedConstants.CreateDeterministicGuid(tenantId, "leavetype", 1);
        var leaveSickId = DevSeedConstants.CreateDeterministicGuid(tenantId, "leavetype", 2);
        var leaveEmergencyId = DevSeedConstants.CreateDeterministicGuid(tenantId, "leavetype", 3);
        var leaveUnpaidId = DevSeedConstants.CreateDeterministicGuid(tenantId, "leavetype", 4);
        var leaveTypes = new[]
        {
            new LeaveType
            {
                Id = leaveAnnualId,
                TenantId = tenantId,
                Code = "ANNUAL",
                NameEn = "Annual Leave",
                NameAr = "إجازة اعتيادية سنوية",
                Category = LeaveCategory.Annual,
                DeductsFromAnnualBalance = true,
                IsPaid = true,
                MaxDaysPerYear = 21,
            },
            new LeaveType
            {
                Id = leaveSickId,
                TenantId = tenantId,
                Code = "SICK",
                NameEn = "Sick Leave",
                NameAr = "إجازة مرضية",
                Category = LeaveCategory.Sick,
                DeductsFromAnnualBalance = false,
                RequiresAttachment = true,
                IsPaid = true,
                MaxDaysPerYear = 30,
            },
            new LeaveType
            {
                Id = leaveEmergencyId,
                TenantId = tenantId,
                Code = "EMERGENCY",
                NameEn = "Casual / Emergency Leave",
                NameAr = "إجازة عارضة",
                Category = LeaveCategory.Casual,
                DeductsFromAnnualBalance = true,
                IsPaid = true,
                MaxConsecutiveDays = 2,
                MaxDaysPerYear = 6,
            },
            new LeaveType
            {
                Id = leaveUnpaidId,
                TenantId = tenantId,
                Code = "UNPAID",
                NameEn = "Unpaid Leave",
                NameAr = "إجازة بدون أجر",
                Category = LeaveCategory.Unpaid,
                DeductsFromAnnualBalance = false,
                IsPaid = false,
            },
        };
        foreach (var lt in leaveTypes)
        {
            if (
                !await context
                    .LeaveTypes.IgnoreQueryFilters()
                    .AnyAsync(
                        x => x.Id == lt.Id || (x.TenantId == tenantId && x.Code == lt.Code),
                        ct
                    )
            )
            {
                await context.LeaveTypes.AddAsync(lt, ct);
            }
        }

        var holidays = new[]
        {
            new PublicHoliday
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "holiday", 1),
                TenantId = tenantId,
                NameEn = "Coptic Christmas Day",
                NameAr = "عيد الميلاد المجيد",
                Date = new DateOnly(todayOnly.Year, 1, 7),
                Year = todayOnly.Year,
                BranchId = null,
            },
            new PublicHoliday
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "holiday", 2),
                TenantId = tenantId,
                NameEn = "Gezira Founding Day Maintenance",
                NameAr = "يوم الصيانة السنوي بالجزيرة",
                Date = new DateOnly(todayOnly.Year, 4, 24),
                Year = todayOnly.Year,
                BranchId = DevSeedConstants.AhlyMainBranchId,
            },
        };
        foreach (var ph in holidays)
        {
            if (
                !await context
                    .PublicHolidays.IgnoreQueryFilters()
                    .AnyAsync(
                        x =>
                            x.Id == ph.Id
                            || (
                                x.TenantId == tenantId
                                && x.Date == ph.Date
                                && x.BranchId == ph.BranchId
                            ),
                        ct
                    )
            )
            {
                await context.PublicHolidays.AddAsync(ph, ct);
            }
        }

        var tarekBalId = DevSeedConstants.CreateDeterministicGuid(tenantId, "leavebal", 1);
        var khaledBalId = DevSeedConstants.CreateDeterministicGuid(tenantId, "leavebal", 2);
        var balances = new[]
        {
            new LeaveBalance
            {
                Id = tarekBalId,
                TenantId = tenantId,
                StaffMemberId = tarek.Id,
                LeaveYear = todayOnly.Year,
                EntitledDays = 21m,
                OpeningBalanceDays = 3m,
                UsedDays = 4m,
                PriorServiceYears = 6,
                EntitlementRuleApplied = "EgyptianLaborLaw_21Days",
            },
            new LeaveBalance
            {
                Id = khaledBalId,
                TenantId = tenantId,
                StaffMemberId = khaled.Id,
                LeaveYear = todayOnly.Year,
                EntitledDays = 21m,
                OpeningBalanceDays = 0m,
                UsedDays = 2m,
                PriorServiceYears = 3,
                EntitlementRuleApplied = "EgyptianLaborLaw_21Days",
            },
        };
        foreach (var lb in balances)
        {
            if (
                !await context
                    .LeaveBalances.IgnoreQueryFilters()
                    .AnyAsync(
                        x =>
                            x.Id == lb.Id
                            || (
                                x.TenantId == tenantId
                                && x.StaffMemberId == lb.StaffMemberId
                                && x.LeaveYear == lb.LeaveYear
                            ),
                        ct
                    )
            )
            {
                await context.LeaveBalances.AddAsync(lb, ct);
            }
        }
        await context.SaveChangesAsync(ct);

        // Two NULL-IdempotencyKey movements in the same tenant explicitly exercise Oracle functional index!
        var movSpecs = new[]
        {
            new LeaveBalanceMovement
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "leavemov", 1),
                TenantId = tenantId,
                LeaveBalanceId = tarekBalId,
                StaffMemberId = tarek.Id,
                MovementType = LeaveBalanceMovementType.StatutoryAccrual,
                AmountDays = 21m,
                BalanceAfter = 24m,
                Reason = "Annual statutory entitlement accrual",
                IdempotencyKey = null,
            },
            new LeaveBalanceMovement
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "leavemov", 2),
                TenantId = tenantId,
                LeaveBalanceId = khaledBalId,
                StaffMemberId = khaled.Id,
                MovementType = LeaveBalanceMovementType.StatutoryAccrual,
                AmountDays = 21m,
                BalanceAfter = 21m,
                Reason = "Annual statutory entitlement accrual (Nasr City)",
                IdempotencyKey = null,
            },
        };
        foreach (var mov in movSpecs)
        {
            if (
                !await context
                    .LeaveBalanceMovements.IgnoreQueryFilters()
                    .AnyAsync(x => x.Id == mov.Id, ct)
            )
            {
                await context.LeaveBalanceMovements.AddAsync(mov, ct);
            }
        }

        var leaveRequests = new[]
        {
            new LeaveRequest
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "leavereq", 1),
                TenantId = tenantId,
                StaffMemberId = youssef.Id,
                LeaveTypeId = leaveAnnualId,
                StartDate = todayOnly.AddDays(10),
                EndDate = todayOnly.AddDays(12),
                TotalDays = 3m,
                Status = LeaveRequestStatus.Pending,
                Reason = "Family travel commitment awaiting supervisor review",
            },
            new LeaveRequest
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "leavereq", 2),
                TenantId = tenantId,
                StaffMemberId = tarek.Id,
                LeaveTypeId = leaveAnnualId,
                StartDate = todayOnly.AddDays(-14),
                EndDate = todayOnly.AddDays(-11),
                TotalDays = 4m,
                Status = LeaveRequestStatus.Approved,
                Reason = "Approved mid-season rest period",
                DecisionByUserId = DevSeedConstants.AhlySuperAdminId.ToString("D"),
                DecisionAt = DateTime.UtcNow.AddDays(-15),
                DecisionReason = "Covered by assistant coach",
            },
            new LeaveRequest
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "leavereq", 3),
                TenantId = tenantId,
                StaffMemberId = khaled.Id,
                LeaveTypeId = leaveEmergencyId,
                StartDate = todayOnly.AddDays(-6),
                EndDate = todayOnly.AddDays(-5),
                TotalDays = 2m,
                Status = LeaveRequestStatus.Rejected,
                Reason = "Last-minute tournament day leave request",
                DecisionByUserId = DevSeedConstants.AhlySuperAdminId.ToString("D"),
                DecisionAt = DateTime.UtcNow.AddDays(-7),
                DecisionReason = "Matchday coverage required at Nasr City",
            },
        };
        foreach (var lr in leaveRequests)
        {
            if (!await context.LeaveRequests.IgnoreQueryFilters().AnyAsync(x => x.Id == lr.Id, ct))
            {
                await context.LeaveRequests.AddAsync(lr, ct);
            }
        }

        // 7. Compensation Baselines (Monthly, Daily, Hourly separated!) + Components
        var compSpecs = new[]
        {
            new CompensationRecord
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "comprecrd", 1),
                TenantId = tenantId,
                StaffMemberId = tarek.Id,
                WageBasis = WageBasis.Monthly,
                BaseRate = 28000m,
                Currency = "EGP",
                EffectiveFrom = todayOnly.AddMonths(-6),
                SourceContractId = contractActiveId,
                ChangeReason = "Annual technical director compensation baseline",
            },
            new CompensationRecord
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "comprecrd", 2),
                TenantId = tenantId,
                StaffMemberId = khaled.Id,
                WageBasis = WageBasis.Daily,
                BaseRate = 850m,
                Currency = "EGP",
                EffectiveFrom = todayOnly.AddMonths(-6),
                SourceContractId = contractExpiringId,
                ChangeReason = "Nasr City shift daily rate",
            },
            new CompensationRecord
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "comprecrd", 3),
                TenantId = tenantId,
                StaffMemberId = youssef.Id,
                WageBasis = WageBasis.Hourly,
                BaseRate = 220m,
                Currency = "EGP",
                EffectiveFrom = todayOnly.AddDays(-35),
                SourceContractId = contractProbationId,
                ChangeReason = "Clinical hourly therapy rate during probation",
            },
        };
        foreach (var cr in compSpecs)
        {
            if (
                !await context
                    .CompensationRecords.IgnoreQueryFilters()
                    .AnyAsync(x => x.Id == cr.Id, ct)
            )
            {
                await context.CompensationRecords.AddAsync(cr, ct);
            }
        }

        var compComponents = new[]
        {
            new CompensationComponent
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "compcomp", 1),
                TenantId = tenantId,
                StaffMemberId = tarek.Id,
                Category = CompensationComponentCategory.Allowance,
                Frequency = CompensationComponentFrequency.MonthlyRecurring,
                Title = "Housing & Transport Allowance",
                Code = "ALW-HOUSING",
                Amount = 3500m,
                Currency = "EGP",
                EffectiveFrom = todayOnly.AddMonths(-6),
                IsTaxable = true,
                IsSubjectToSocialInsurance = false,
                Status = CompensationComponentStatus.Active,
            },
            new CompensationComponent
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "compcomp", 2),
                TenantId = tenantId,
                StaffMemberId = tarek.Id,
                Category = CompensationComponentCategory.Bonus,
                Frequency = CompensationComponentFrequency.OneTime,
                Title = "Tournament Qualification Bonus",
                Code = "BON-CHAMP",
                Amount = 5000m,
                Currency = "EGP",
                EffectiveFrom = todayOnly.AddDays(-25),
                EffectiveTo = todayOnly,
                IsTaxable = true,
                IsSubjectToSocialInsurance = false,
                Status = CompensationComponentStatus.Active,
            },
            new CompensationComponent
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "compcomp", 3),
                TenantId = tenantId,
                StaffMemberId = tarek.Id,
                Category = CompensationComponentCategory.Deduction,
                Frequency = CompensationComponentFrequency.MonthlyRecurring,
                Title = "Private Medical Plan Co-Pay",
                Code = "DED-MED",
                Amount = 600m,
                Currency = "EGP",
                EffectiveFrom = todayOnly.AddMonths(-6),
                IsTaxable = false,
                IsSubjectToSocialInsurance = false,
                Status = CompensationComponentStatus.Active,
            },
        };
        foreach (var cc in compComponents)
        {
            if (
                !await context
                    .CompensationComponents.IgnoreQueryFilters()
                    .AnyAsync(x => x.Id == cc.Id, ct)
            )
            {
                await context.CompensationComponents.AddAsync(cc, ct);
            }
        }

        // 8. Payroll Periods (2) + Payroll Runs (Finalized + Draft) + Employee Results + Line Items (EG Statutory)
        var priorMonth = todayOnly.AddMonths(-1);
        var ppClosedId = DevSeedConstants.CreateDeterministicGuid(tenantId, "payperiod", 1);
        var ppOpenId = DevSeedConstants.CreateDeterministicGuid(tenantId, "payperiod", 2);
        var periods = new[]
        {
            new PayrollPeriod
            {
                Id = ppClosedId,
                TenantId = tenantId,
                Year = priorMonth.Year,
                Month = priorMonth.Month,
                StartDate = new DateOnly(priorMonth.Year, priorMonth.Month, 1),
                EndDate = new DateOnly(
                    priorMonth.Year,
                    priorMonth.Month,
                    DateTime.DaysInMonth(priorMonth.Year, priorMonth.Month)
                ),
                Name = $"{priorMonth:MMMM yyyy} Payroll",
                Status = PayrollPeriodStatus.Closed,
            },
            new PayrollPeriod
            {
                Id = ppOpenId,
                TenantId = tenantId,
                Year = todayOnly.Year,
                Month = todayOnly.Month,
                StartDate = new DateOnly(todayOnly.Year, todayOnly.Month, 1),
                EndDate = new DateOnly(
                    todayOnly.Year,
                    todayOnly.Month,
                    DateTime.DaysInMonth(todayOnly.Year, todayOnly.Month)
                ),
                Name = $"{todayOnly:MMMM yyyy} Payroll",
                Status = PayrollPeriodStatus.Open,
            },
        };
        foreach (var pp in periods)
        {
            if (
                !await context
                    .PayrollPeriods.IgnoreQueryFilters()
                    .AnyAsync(
                        x =>
                            x.Id == pp.Id
                            || (x.TenantId == tenantId && x.Year == pp.Year && x.Month == pp.Month),
                        ct
                    )
            )
            {
                await context.PayrollPeriods.AddAsync(pp, ct);
            }
        }
        await context.SaveChangesAsync(ct);

        var runFinalId = DevSeedConstants.CreateDeterministicGuid(tenantId, "payrun", 1);
        var runDraftId = DevSeedConstants.CreateDeterministicGuid(tenantId, "payrun", 2);
        if (!await context.PayrollRuns.IgnoreQueryFilters().AnyAsync(x => x.Id == runFinalId, ct))
        {
            await context.PayrollRuns.AddAsync(
                new PayrollRun
                {
                    Id = runFinalId,
                    TenantId = tenantId,
                    PayrollPeriodId = ppClosedId,
                    RunNumber = $"PAY-{priorMonth:yyyyMM}-001",
                    RunDate = DateTimeOffset.UtcNow.AddMonths(-1),
                    Status = PayrollRunStatus.Finalized,
                    TotalGrossEarnings = 36500m,
                    TotalNetPayable = 29061.75m,
                    TotalEmployeesCount = 1,
                    NeedsReviewCount = 0,
                    FinalizedAtUtc = DateTimeOffset.UtcNow.AddDays(-25),
                    FinalizedBy = "ahly.payroll_officer@scripe-dev.local",
                    PaymentStatus = PayrollPaymentStatus.Reconciled,
                    PaymentReference = "NBE-WIR-2026-9914",
                    PaymentMethod = "BankTransfer",
                },
                ct
            );
        }
        if (!await context.PayrollRuns.IgnoreQueryFilters().AnyAsync(x => x.Id == runDraftId, ct))
        {
            await context.PayrollRuns.AddAsync(
                new PayrollRun
                {
                    Id = runDraftId,
                    TenantId = tenantId,
                    PayrollPeriodId = ppOpenId,
                    RunNumber = $"PAY-{todayOnly:yyyyMM}-001",
                    RunDate = DateTimeOffset.UtcNow,
                    Status = PayrollRunStatus.Draft,
                    TotalGrossEarnings = 31500m,
                    TotalNetPayable = 25245.50m,
                    TotalEmployeesCount = 1,
                    NeedsReviewCount = 1,
                    PaymentStatus = PayrollPaymentStatus.NotReported,
                },
                ct
            );
        }
        await context.SaveChangesAsync(ct);

        var empResultId = DevSeedConstants.CreateDeterministicGuid(tenantId, "payemp", 1);
        if (
            !await context
                .PayrollEmployeeResults.IgnoreQueryFilters()
                .AnyAsync(x => x.Id == empResultId, ct)
        )
        {
            var result = new PayrollEmployeeResult
            {
                Id = empResultId,
                TenantId = tenantId,
                PayrollRunId = runFinalId,
                StaffMemberId = tarek.Id,
                WageBasis = WageBasis.Monthly,
                BaseRate = 28000m,
                BaseEarnings = 28000m,
                RecurringAllowances = 3500m,
                OneOffEarnings = 5000m,
                RecordedDeductions = 600m,
                GrossEarnings = 36500m,
                EmployeeStatutoryWithholdings = 6838.25m,
                EmployerStatutoryContributions = 5250m,
                NetPayable = 29061.75m,
            };
            await context.PayrollEmployeeResults.AddAsync(result, ct);
            await context.SaveChangesAsync(ct);

            var lineItems = new[]
            {
                new PayrollLineItem
                {
                    Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "payline", 1),
                    TenantId = tenantId,
                    PayrollEmployeeResultId = empResultId,
                    LineType = PayrollLineType.BaseWage,
                    Description = "Monthly Base Salary",
                    Amount = 28000m,
                    CalculationDetails = "28,000 EGP Monthly",
                },
                new PayrollLineItem
                {
                    Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "payline", 2),
                    TenantId = tenantId,
                    PayrollEmployeeResultId = empResultId,
                    LineType = PayrollLineType.Allowance,
                    Description = "Housing & Transport Allowance",
                    Amount = 3500m,
                },
                new PayrollLineItem
                {
                    Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "payline", 3),
                    TenantId = tenantId,
                    PayrollEmployeeResultId = empResultId,
                    LineType = PayrollLineType.EmployeeSocialInsurance,
                    Description = "Employee Social Insurance (11%)",
                    Amount = -3080m,
                    CalculationDetails = "11% of insured wage",
                },
                new PayrollLineItem
                {
                    Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "payline", 4),
                    TenantId = tenantId,
                    PayrollEmployeeResultId = empResultId,
                    LineType = PayrollLineType.EmployerSocialInsurance,
                    Description = "Employer Social Insurance (18.75% non-deducted)",
                    Amount = 5250m,
                    CalculationDetails = "Employer contribution",
                },
                new PayrollLineItem
                {
                    Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "payline", 5),
                    TenantId = tenantId,
                    PayrollEmployeeResultId = empResultId,
                    LineType = PayrollLineType.IncomeTaxWithholding,
                    Description = "Income Tax Withholding",
                    Amount = -3740m,
                },
                new PayrollLineItem
                {
                    Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "payline", 6),
                    TenantId = tenantId,
                    PayrollEmployeeResultId = empResultId,
                    LineType = PayrollLineType.MartyrsFund,
                    Description = "Martyrs Fund Contribution (0.05%)",
                    Amount = -18.25m,
                },
            };
            await context.PayrollLineItems.AddRangeAsync(lineItems, ct);
        }

        var empDraftResultId = DevSeedConstants.CreateDeterministicGuid(tenantId, "payemp", 2);
        if (
            !await context
                .PayrollEmployeeResults.IgnoreQueryFilters()
                .AnyAsync(x => x.Id == empDraftResultId, ct)
        )
        {
            var draftResult = new PayrollEmployeeResult
            {
                Id = empDraftResultId,
                TenantId = tenantId,
                PayrollRunId = runDraftId,
                StaffMemberId = tarek.Id,
                WageBasis = WageBasis.Monthly,
                BaseRate = 28000m,
                BaseEarnings = 28000m,
                RecurringAllowances = 3500m,
                OneOffEarnings = 0m,
                RecordedDeductions = 0m,
                GrossEarnings = 31500m,
                EmployeeStatutoryWithholdings = 6254.50m,
                EmployerStatutoryContributions = 5250m,
                NetPayable = 25245.50m,
                RequiresReview = true,
                ReviewReason = "Verify mid-month overtime punch exception",
            };
            await context.PayrollEmployeeResults.AddAsync(draftResult, ct);
            await context.SaveChangesAsync(ct);

            var draftLineItems = new[]
            {
                new PayrollLineItem
                {
                    Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "payline", 10),
                    TenantId = tenantId,
                    PayrollEmployeeResultId = empDraftResultId,
                    LineType = PayrollLineType.BaseWage,
                    Description = "Monthly Base Salary",
                    Amount = 28000m,
                    CalculationDetails = "28,000 EGP Monthly",
                },
                new PayrollLineItem
                {
                    Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "payline", 11),
                    TenantId = tenantId,
                    PayrollEmployeeResultId = empDraftResultId,
                    LineType = PayrollLineType.Allowance,
                    Description = "Housing & Transport Allowance",
                    Amount = 3500m,
                },
                new PayrollLineItem
                {
                    Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "payline", 12),
                    TenantId = tenantId,
                    PayrollEmployeeResultId = empDraftResultId,
                    LineType = PayrollLineType.EmployeeSocialInsurance,
                    Description = "Employee Social Insurance (11%)",
                    Amount = -3080m,
                    CalculationDetails = "11% of insured wage",
                },
                new PayrollLineItem
                {
                    Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "payline", 13),
                    TenantId = tenantId,
                    PayrollEmployeeResultId = empDraftResultId,
                    LineType = PayrollLineType.EmployerSocialInsurance,
                    Description = "Employer Social Insurance (18.75% non-deducted)",
                    Amount = 5250m,
                    CalculationDetails = "Employer contribution",
                },
                new PayrollLineItem
                {
                    Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "payline", 14),
                    TenantId = tenantId,
                    PayrollEmployeeResultId = empDraftResultId,
                    LineType = PayrollLineType.IncomeTaxWithholding,
                    Description = "Income Tax Withholding",
                    Amount = -3158.75m,
                },
                new PayrollLineItem
                {
                    Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "payline", 15),
                    TenantId = tenantId,
                    PayrollEmployeeResultId = empDraftResultId,
                    LineType = PayrollLineType.MartyrsFund,
                    Description = "Martyrs Fund Contribution (0.05%)",
                    Amount = -15.75m,
                },
            };
            await context.PayrollLineItems.AddRangeAsync(draftLineItems, ct);
        }

        // 9. Candidates (5+ across stages with distinct Official Job vs Proposed Job Title) + Interviews + Activities
        var candidateSpecs = new[]
        {
            new Candidate
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "cand", 1),
                TenantId = tenantId,
                CandidateCode = "CND-000001",
                FullName = "Hossam El-Badry",
                Email = "hossam.candidate@example.com",
                Phone = "+201055667701",
                JobDefinitionId = jobHeadCoachId,
                AppliedJobTitle = "U-19 Technical Tactical Coach",
                JobGradeId = DevSeedConstants.CreateDeterministicGuid(tenantId, "jobgrade", 3),
                IntendedBranchId = DevSeedConstants.AhlyMainBranchId,
                IntendedDepartmentId = DevSeedConstants.AhlyYouthCoachingDeptId,
                ApplicationDate = utcToday.AddDays(-12),
                Source = "UEFA Network Referral",
                Status = CandidateStatus.InterviewScheduled,
                DecisionReason = "Strong CAF A tactical portfolio",
            },
            new Candidate
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "cand", 2),
                TenantId = tenantId,
                CandidateCode = "CND-000002",
                FullName = "Mariam Nabil",
                Email = "mariam.candidate@example.com",
                Phone = "+201055667702",
                JobDefinitionId = jobPhysioId,
                AppliedJobTitle = "Academy Sports Nutrition & Rehab Lead",
                JobGradeId = DevSeedConstants.CreateDeterministicGuid(tenantId, "jobgrade", 2),
                IntendedBranchId = DevSeedConstants.AhlyMainBranchId,
                IntendedDepartmentId = DevSeedConstants.AhlyMedicalDeptId,
                ApplicationDate = utcToday.AddDays(-18),
                Source = "LinkedIn",
                Status = CandidateStatus.Accepted,
                DecisionReason = "Approved by medical committee; ready to convert to employee",
            },
            new Candidate
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "cand", 3),
                TenantId = tenantId,
                CandidateCode = "CND-000003",
                FullName = "Seif El-Din Adel",
                Email = "seif.candidate@example.com",
                Phone = "+201055667703",
                JobDefinitionId = jobCoordId,
                AppliedJobTitle = "Junior Matchday Operations Assistant",
                JobGradeId = DevSeedConstants.CreateDeterministicGuid(tenantId, "jobgrade", 1),
                IntendedBranchId = DevSeedConstants.AhlyEastBranchId,
                IntendedDepartmentId = DevSeedConstants.AhlyOpsDeptId,
                ApplicationDate = utcToday.AddDays(-7),
                Source = "Club Portal",
                Status = CandidateStatus.Screening,
            },
            new Candidate
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "cand", 4),
                TenantId = tenantId,
                CandidateCode = "CND-000004",
                FullName = "Rana Tarek",
                Email = "rana.candidate@example.com",
                Phone = "+201055667704",
                JobDefinitionId = jobCoordId,
                AppliedJobTitle = "Academy Scheduling Coordinator",
                JobGradeId = DevSeedConstants.CreateDeterministicGuid(tenantId, "jobgrade", 2),
                IntendedBranchId = DevSeedConstants.AhlyMainBranchId,
                IntendedDepartmentId = DevSeedConstants.AhlyCoachingDeptId,
                ApplicationDate = utcToday.AddDays(-3),
                Source = "LinkedIn",
                Status = CandidateStatus.New,
            },
            new Candidate
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "cand", 5),
                TenantId = tenantId,
                CandidateCode = "CND-000005",
                FullName = "Wael Mostafa",
                Email = "wael.candidate@example.com",
                Phone = "+201055667705",
                JobDefinitionId = jobHeadCoachId,
                AppliedJobTitle = "Goalkeeping Specialist Coach",
                JobGradeId = DevSeedConstants.CreateDeterministicGuid(tenantId, "jobgrade", 3),
                IntendedBranchId = DevSeedConstants.AhlyEastBranchId,
                IntendedDepartmentId = DevSeedConstants.AhlyOpsDeptId,
                ApplicationDate = utcToday.AddDays(-22),
                Source = "Agency",
                Status = CandidateStatus.Rejected,
                DecisionReason = "Did not meet minimum FIFA coaching license tier",
            },
        };
        foreach (var cand in candidateSpecs)
        {
            if (
                !await context
                    .Candidates.IgnoreQueryFilters()
                    .AnyAsync(
                        x =>
                            x.Id == cand.Id
                            || (x.TenantId == tenantId && x.CandidateCode == cand.CandidateCode),
                        ct
                    )
            )
            {
                await context.Candidates.AddAsync(cand, ct);
            }
        }
        await context.SaveChangesAsync(ct);

        var interviewSpecs = new[]
        {
            new CandidateInterview
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "candint", 1),
                TenantId = tenantId,
                CandidateId = candidateSpecs[0].Id,
                RoundNumber = 1,
                InterviewType = InterviewType.PracticalField,
                ScheduledStartUtc = utcToday.AddDays(2).AddHours(14),
                ScheduledEndUtc = utcToday.AddDays(2).AddHours(15),
                InterviewerStaffMemberId = tarek.Id,
                InterviewerName = tarek.DisplayName,
                LocationOrLink = "Gezira Pitch 1",
                Status = InterviewStatus.Scheduled,
            },
            new CandidateInterview
            {
                Id = DevSeedConstants.CreateDeterministicGuid(tenantId, "candint", 2),
                TenantId = tenantId,
                CandidateId = candidateSpecs[1].Id,
                RoundNumber = 1,
                InterviewType = InterviewType.Panel,
                ScheduledStartUtc = utcToday.AddDays(-10).AddHours(11),
                ScheduledEndUtc = utcToday.AddDays(-10).AddHours(12),
                InterviewerStaffMemberId = nadia.Id,
                InterviewerName = nadia.DisplayName,
                LocationOrLink = "Gezira HQ Boardroom",
                Status = InterviewStatus.Completed,
                Score = 92,
                Recommendation = InterviewRecommendation.StrongHire,
                EvaluationSummary = "Outstanding sports physiotherapy & rehabilitation background",
            },
        };
        foreach (var iv in interviewSpecs)
        {
            if (
                !await context
                    .CandidateInterviews.IgnoreQueryFilters()
                    .AnyAsync(x => x.Id == iv.Id, ct)
            )
            {
                await context.CandidateInterviews.AddAsync(iv, ct);
            }
        }

        var candActId = DevSeedConstants.CreateDeterministicGuid(tenantId, "candact", 1);
        if (
            !await context
                .CandidateActivities.IgnoreQueryFilters()
                .AnyAsync(x => x.Id == candActId, ct)
        )
        {
            await context.CandidateActivities.AddAsync(
                new CandidateActivity
                {
                    Id = candActId,
                    TenantId = tenantId,
                    CandidateId = candidateSpecs[1].Id,
                    ActivityType = "StageTransition",
                    PreviousStatus = CandidateStatus.Interviewed,
                    NewStatus = CandidateStatus.Accepted,
                    Summary = "Candidate accepted physiotherapy lead offer",
                    Details = "Ready for HR conversion into StaffMember profile",
                    PerformedByUserId = DevSeedConstants.AhlySuperAdminId,
                    PerformedByName = "ahlyadmin",
                    OccurredAtUtc = DateTime.UtcNow.AddDays(-9),
                },
                ct
            );
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation("AHLY 17-domain HRMS UAT data seeded/verified idempotently ✅");
    }
}
