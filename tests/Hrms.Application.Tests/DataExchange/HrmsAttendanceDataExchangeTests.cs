using System.Text;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Core.Infrastructure.Database;
using Core.Infrastructure.DataExchange;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Infrastructure.DataExchange;
using Hrms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Hrms.Application.Tests.DataExchange;

/// <summary>
/// Parity, security, batching, domain-invariant, SAX rejected-workbook, and CSV round-trip
/// verification suite for <see cref="HrmsAttendanceDataExchangeProvider"/> (<c>hrms.attendance</c>).
/// </summary>
public sealed class HrmsAttendanceDataExchangeTests
{
    private static string? ResolveOptionalEvidenceDir()
    {
        var dir = Environment.GetEnvironmentVariable("SCRIPE_EVIDENCE_DIR");
        return string.IsNullOrWhiteSpace(dir) ? null : dir.Trim();
    }

    private static ICurrentUser CreateActor(
        Guid tenantId,
        Guid? userId = null,
        bool isSystemProtected = true
    )
    {
        var user = Substitute.For<ICurrentUser>();
        user.Id.Returns(userId ?? Guid.NewGuid());
        user.TenantId.Returns(tenantId);
        user.EffectiveTenantId.Returns(tenantId);
        user.IsAuthenticated.Returns(true);
        user.IsSystemProtectedAdmin.Returns(isSystemProtected);
        user.CanAccessTenant(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>() == tenantId);
        return user;
    }

    private static IOperationalScopeAccessResolver CreateTenantWideScopeResolver(Guid tenantId)
    {
        var resolver = Substitute.For<IOperationalScopeAccessResolver>();
        resolver
            .HasTenantWideScopeAsync(
                tenantId,
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        resolver
            .CanAccessBranchAsync(
                tenantId,
                Arg.Any<Guid>(),
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        return resolver;
    }

    private static IIdEncryptionService CreateIdEncryption()
    {
        var enc = Substitute.For<IIdEncryptionService>();
        enc.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>():N}");
        enc.TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var raw = ci.Arg<string>();
                if (
                    !string.IsNullOrWhiteSpace(raw)
                    && raw.StartsWith("enc-", StringComparison.Ordinal)
                    && Guid.TryParseExact(raw[4..], "N", out var g)
                )
                {
                    return g;
                }
                return (Guid?)null;
            });
        return enc;
    }

    private static PostgreSqlHrmsDbContext CreateDb(ICurrentUser currentUser)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlHrmsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new PostgreSqlHrmsDbContext(
            options,
            new DatabaseOptions { Mode = "Single", Provider = "PostgreSql" },
            currentUser
        );
    }

    private static DataExchangeExecutionContext CreateContext(
        Guid tenantId,
        DataExchangeImportMode mode,
        Guid? actorUserId = null,
        string? timeZoneId = "UTC",
        params string[] mappedFields
    )
    {
        var fields =
            mappedFields.Length > 0
                ? mappedFields
                :
                [
                    "EmployeeCode",
                    "Date",
                    "CheckInTime",
                    "CheckOutTime",
                    "Timezone",
                    "ShiftCode",
                    "ExternalRowKey",
                    "Notes",
                ];

        return new DataExchangeExecutionContext(
            TenantId: tenantId,
            ActorUserId: actorUserId ?? Guid.NewGuid(),
            JobId: Guid.NewGuid(),
            Mode: mode,
            MappedFields: fields.ToHashSet(StringComparer.OrdinalIgnoreCase),
            OnboardingMode: DataExchangeIdentityOnboardingMode.StagedPendingInvite,
            AllowCreateMissingLookups: false,
            TimeZoneId: timeZoneId,
            CancellationToken: CancellationToken.None
        );
    }

    private static DataExchangeRowPayload MakeRow(
        int rowNumber,
        string employeeCode,
        string date,
        string? checkIn,
        string? checkOut,
        string? timezone = null,
        string? shiftCode = null,
        string? externalRowKey = null,
        string? notes = null
    )
    {
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["EmployeeCode"] = employeeCode,
            ["Date"] = date,
            ["CheckInTime"] = checkIn,
            ["CheckOutTime"] = checkOut,
            ["Timezone"] = timezone,
            ["ShiftCode"] = shiftCode,
            ["ExternalRowKey"] = externalRowKey,
            ["Notes"] = notes,
        };
        return new DataExchangeRowPayload(
            "Data",
            rowNumber,
            externalRowKey,
            values,
            new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
        );
    }

    [Fact]
    public async Task Descriptor_ReusesExistingHrmsPermissionsAndFeaturesWithoutUnapprovedKeys()
    {
        var tenantId = Guid.NewGuid();
        var actor = CreateActor(tenantId);
        await using var db = CreateDb(actor);

        var provider = new HrmsAttendanceDataExchangeProvider(db);
        var desc = await provider.GetDescriptorAsync(tenantId);

        desc.EntityKey.Should().Be("hrms.attendance");
        desc.OwningModule.Should().Be("Hrms");
        desc.RequiredFeatureKey.Should().Be("Hrms.Enabled");
        desc.ModuleImportFeatureKey.Should().Be("DataTransfer.Import");
        desc.RequiredImportPermission.Should().Be("attendance-records.import");
        desc.RequiredExportPermission.Should().Be("attendance-records.view");
        desc.RequiredCreatePermission.Should().Be("attendance-records.create");
        desc.RequiredUpdatePermission.Should().Be("attendance-records.update");
        desc.RequiredViewPermission.Should().Be("attendance-records.view");
        desc.QuotaResourceType.Should().BeNull();
        desc.QuotaFeatureKey.Should().BeNull();
        desc.SupportedModes.Should()
            .BeEquivalentTo([
                DataExchangeImportMode.Insert,
                DataExchangeImportMode.Update,
                DataExchangeImportMode.Upsert,
            ]);
    }

    [Fact]
    public async Task ExecuteChunk_EnforcesClosedPayrollPeriodLockAndFinalizedRunLock()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var actor = CreateActor(tenantId, actorId);
        var scopeResolver = CreateTenantWideScopeResolver(tenantId);
        await using var db = CreateDb(actor);

        var staff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EmployeeCode = "EMP-LOCK-01",
            FirstName = "Kareem",
            LastName = "Nabil",
            IsActive = true,
        };
        db.StaffMembers.Add(staff);

        var closedPeriod = new PayrollPeriod
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Year = 2026,
            Month = 4,
            StartDate = new DateOnly(2026, 4, 1),
            EndDate = new DateOnly(2026, 4, 30),
            Name = "April 2026",
            Status = PayrollPeriodStatus.Closed,
        };
        var finalizedOpenPeriod = new PayrollPeriod
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Year = 2026,
            Month = 5,
            StartDate = new DateOnly(2026, 5, 1),
            EndDate = new DateOnly(2026, 5, 31),
            Name = "May 2026",
            Status = PayrollPeriodStatus.Open,
        };
        var openPeriod = new PayrollPeriod
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Year = 2026,
            Month = 6,
            StartDate = new DateOnly(2026, 6, 1),
            EndDate = new DateOnly(2026, 6, 30),
            Name = "June 2026",
            Status = PayrollPeriodStatus.Open,
        };
        db.PayrollPeriods.AddRange(closedPeriod, finalizedOpenPeriod, openPeriod);
        db.PayrollRuns.Add(
            new PayrollRun
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PayrollPeriodId = finalizedOpenPeriod.Id,
                RunNumber = "PAY-202605-001",
                RunDate = DateTimeOffset.UtcNow,
                Status = PayrollRunStatus.Finalized,
            }
        );
        await db.SaveChangesAsync();

        var provider = new HrmsAttendanceDataExchangeProvider(db, actor, scopeResolver);
        var rows = new[]
        {
            MakeRow(2, "EMP-LOCK-01", "2026-04-15", "08:00", "16:00"),
            MakeRow(3, "EMP-LOCK-01", "2026-05-15", "08:00", "16:00"),
            MakeRow(4, "EMP-LOCK-01", "2026-06-15", "08:00", "16:00"),
        };

        var res = await provider.ExecuteChunkAsync(
            rows,
            CreateContext(tenantId, DataExchangeImportMode.Insert, actorId)
        );

        res.ConfirmedNewCount.Should().Be(1);
        res.Outcomes[0].Success.Should().BeFalse();
        res.Outcomes[0].ErrorCode.Should().Be("CLOSED_PAYROLL_PERIOD");
        res.Outcomes[1].Success.Should().BeFalse();
        res.Outcomes[1].ErrorCode.Should().Be("CLOSED_PAYROLL_PERIOD");
        res.Outcomes[2].Success.Should().BeTrue();
    }

    [Fact]
    public async Task ExecuteChunk_ValidatesShiftsSchedulesAndClockInOutOrdering()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var actor = CreateActor(tenantId, actorId);
        var scopeResolver = CreateTenantWideScopeResolver(tenantId);
        await using var db = CreateDb(actor);

        var staff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EmployeeCode = "EMP-SH-01",
            FirstName = "Salma",
            LastName = "Tarek",
            IsActive = true,
        };
        var dayShift = new ShiftTemplate
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = "SH-DAY",
            Name = "Day Shift",
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            IsOvernight = false,
            DurationHours = 8m,
            GraceLateMinutes = 15,
            GraceEarlyDepartureMinutes = 15,
            IsActive = true,
        };
        var nightShift = new ShiftTemplate
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = "SH-NIGHT",
            Name = "Night Shift",
            StartTime = new TimeSpan(22, 0, 0),
            EndTime = new TimeSpan(6, 0, 0),
            IsOvernight = true,
            DurationHours = 8m,
            GraceLateMinutes = 10,
            GraceEarlyDepartureMinutes = 10,
            IsActive = true,
        };
        var inactiveShift = new ShiftTemplate
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = "SH-OLD",
            Name = "Retired Shift",
            StartTime = new TimeSpan(8, 0, 0),
            EndTime = new TimeSpan(16, 0, 0),
            DurationHours = 8m,
            IsActive = false,
        };
        db.StaffMembers.Add(staff);
        db.ShiftTemplates.AddRange(dayShift, nightShift, inactiveShift);
        await db.SaveChangesAsync();

        var provider = new HrmsAttendanceDataExchangeProvider(db, actor, scopeResolver);
        var rows = new[]
        {
            // Valid day shift with 30m late (exceeds 15m grace) and 1h overtime
            MakeRow(2, "EMP-SH-01", "2026-06-01", "09:30", "18:30", shiftCode: "SH-DAY"),
            // Non-overnight day shift with swapped times (17:00 -> 08:00) -> rejected
            MakeRow(3, "EMP-SH-01", "2026-06-02", "17:00", "08:00", shiftCode: "SH-DAY"),
            // Valid overnight shift (22:00 -> 06:00) -> 8h Present
            MakeRow(4, "EMP-SH-01", "2026-06-03", "22:00", "06:00", shiftCode: "SH-NIGHT"),
            // Explicit ISO timestamps with CheckOut < CheckIn -> rejected
            MakeRow(5, "EMP-SH-01", "2026-06-04", "2026-06-04T17:00:00Z", "2026-06-04T08:00:00Z"),
            // Unknown shift code -> rejected
            MakeRow(6, "EMP-SH-01", "2026-06-05", "09:00", "17:00", shiftCode: "SH-MISSING"),
            // Inactive shift code -> rejected
            MakeRow(7, "EMP-SH-01", "2026-06-06", "09:00", "17:00", shiftCode: "SH-OLD"),
        };

        var res = await provider.ExecuteChunkAsync(
            rows,
            CreateContext(tenantId, DataExchangeImportMode.Insert, actorId)
        );

        res.ConfirmedNewCount.Should().Be(2);
        res.Outcomes[0].Success.Should().BeTrue();
        res.Outcomes[1].Success.Should().BeFalse();
        res.Outcomes[1].ErrorCode.Should().Be("INVALID_TIME_RANGE");
        res.Outcomes[2].Success.Should().BeTrue();
        res.Outcomes[3].Success.Should().BeFalse();
        res.Outcomes[3].ErrorCode.Should().Be("INVALID_TIME_RANGE");
        res.Outcomes[4].Success.Should().BeFalse();
        res.Outcomes[4].ErrorCode.Should().Be("SHIFT_NOT_FOUND");
        res.Outcomes[5].Success.Should().BeFalse();
        res.Outcomes[5].ErrorCode.Should().Be("INACTIVE_SHIFT");

        var dayRecord = await db.AttendanceRecords.FirstAsync(r =>
            r.Date == new DateOnly(2026, 6, 1)
        );
        dayRecord.ShiftTemplateId.Should().Be(dayShift.Id);
        dayRecord.LateMinutes.Should().Be(30);
        dayRecord.IsLateExceedingGrace.Should().BeTrue();
        dayRecord.TotalWorkedHours.Should().Be(9.00m);
        dayRecord.RecordedOvertimeMinutes.Should().Be(60);

        var nightRecord = await db.AttendanceRecords.FirstAsync(r =>
            r.Date == new DateOnly(2026, 6, 3)
        );
        nightRecord.ShiftTemplateId.Should().Be(nightShift.Id);
        nightRecord.TotalWorkedHours.Should().Be(8.00m);
        nightRecord.Status.Should().Be(AttendanceStatus.Present);
    }

    [Fact]
    public async Task OverwriteExistingNonCorrected_Regression_UpdatesNonCorrectedAndProtectsManuallyCorrected()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var actor = CreateActor(tenantId, actorId);
        var scopeResolver = CreateTenantWideScopeResolver(tenantId);
        await using var db = CreateDb(actor);

        var staff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EmployeeCode = "EMP-REG-01",
            FirstName = "Nadia",
            LastName = "Fawzy",
            IsActive = true,
        };
        db.StaffMembers.Add(staff);

        var nonCorrected = new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            StaffMemberId = staff.Id,
            Date = new DateOnly(2026, 6, 10),
            CheckInTime = new DateTimeOffset(2026, 6, 10, 9, 0, 0, TimeSpan.Zero),
            CheckOutTime = new DateTimeOffset(2026, 6, 10, 16, 0, 0, TimeSpan.Zero),
            TotalWorkedHours = 7.00m,
            IsManuallyCorrected = false,
            Source = AttendanceSource.Import,
            Status = AttendanceStatus.Present,
        };
        var manuallyCorrected = new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            StaffMemberId = staff.Id,
            Date = new DateOnly(2026, 6, 11),
            CheckInTime = new DateTimeOffset(2026, 6, 11, 9, 0, 0, TimeSpan.Zero),
            CheckOutTime = new DateTimeOffset(2026, 6, 11, 18, 0, 0, TimeSpan.Zero),
            TotalWorkedHours = 9.00m,
            IsManuallyCorrected = true,
            Source = AttendanceSource.Manual,
            Status = AttendanceStatus.Present,
            Notes = "HR approved manual correction",
        };
        db.AttendanceRecords.AddRange(nonCorrected, manuallyCorrected);
        await db.SaveChangesAsync();

        var provider = new HrmsAttendanceDataExchangeProvider(db, actor, scopeResolver);
        var rows = new[]
        {
            MakeRow(2, "EMP-REG-01", "2026-06-10", "08:00", "17:00"),
            MakeRow(3, "EMP-REG-01", "2026-06-11", "08:00", "15:00"),
            MakeRow(4, "EMP-REG-01", "2026-06-12", "08:00", "16:00"),
        };

        // 1. Insert mode (OverwriteExistingNonCorrected = false): rejects BOTH existing records, creates only 06-12
        var insertRes = await provider.ExecuteChunkAsync(
            rows,
            CreateContext(tenantId, DataExchangeImportMode.Insert, actorId)
        );
        insertRes.ConfirmedNewCount.Should().Be(1);
        insertRes.Outcomes[0].Success.Should().BeFalse();
        insertRes.Outcomes[0].ErrorCode.Should().Be("DUPLICATE_ATTENDANCE");
        insertRes.Outcomes[1].Success.Should().BeFalse();
        insertRes.Outcomes[1].ErrorCode.Should().Be("MANUALLY_CORRECTED_PROTECTED");
        insertRes.Outcomes[2].Success.Should().BeTrue();
        (await db.AttendanceRecords.FindAsync(nonCorrected.Id))!
            .TotalWorkedHours.Should()
            .Be(7.00m);

        // 2. Upsert mode (OverwriteExistingNonCorrected = true): updates 06-10 (non-corrected) to 9.00h,
        //    while STILL protecting 06-11 (IsManuallyCorrected = true)!
        var upsertRows = new[]
        {
            MakeRow(2, "EMP-REG-01", "2026-06-10", "08:00", "17:00"),
            MakeRow(3, "EMP-REG-01", "2026-06-11", "08:00", "15:00"),
        };
        var upsertRes = await provider.ExecuteChunkAsync(
            upsertRows,
            CreateContext(tenantId, DataExchangeImportMode.Upsert, actorId)
        );

        upsertRes.ConfirmedNewCount.Should().Be(0);
        upsertRes.Outcomes[0].Success.Should().BeTrue();
        upsertRes.Outcomes[0].WasCreated.Should().BeFalse();
        upsertRes.Outcomes[1].Success.Should().BeFalse();
        upsertRes.Outcomes[1].ErrorCode.Should().Be("MANUALLY_CORRECTED_PROTECTED");

        var updatedNonCorrected = await db.AttendanceRecords.FindAsync(nonCorrected.Id);
        updatedNonCorrected!.TotalWorkedHours.Should().Be(9.00m);
        updatedNonCorrected.IsManuallyCorrected.Should().BeFalse();

        var preservedCorrected = await db.AttendanceRecords.FindAsync(manuallyCorrected.Id);
        preservedCorrected!.TotalWorkedHours.Should().Be(9.00m);
        preservedCorrected.IsManuallyCorrected.Should().BeTrue();
        preservedCorrected.Notes.Should().Be("HR approved manual correction");
    }

    [Fact]
    public async Task ExecuteChunk_Batches550RowsIntoAtMost500PerBatchWithoutPerRowScopeCalls()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var actor = CreateActor(tenantId, actorId, isSystemProtected: false);
        var scopeResolver = Substitute.For<IOperationalScopeAccessResolver>();
        scopeResolver
            .HasTenantWideScopeAsync(
                tenantId,
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        scopeResolver
            .GetAccessibleBranchIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            )
            .Returns(new[] { branchId });

        await using var db = CreateDb(actor);

        var staff = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            HomeBranchId = branchId,
            EmployeeCode = "EMP-BULK-01",
            FirstName = "Omar",
            LastName = "Zaki",
            IsActive = true,
        };
        db.StaffMembers.Add(staff);
        await db.SaveChangesAsync();

        var startDate = new DateOnly(2025, 1, 1);
        var rows = Enumerable
            .Range(0, 550)
            .Select(i =>
                MakeRow(
                    i + 2,
                    "EMP-BULK-01",
                    startDate.AddDays(i).ToString("yyyy-MM-dd"),
                    "08:30",
                    "16:30"
                )
            )
            .ToList();

        var provider = new HrmsAttendanceDataExchangeProvider(db, actor, scopeResolver);
        var res = await provider.ExecuteChunkAsync(
            rows,
            CreateContext(tenantId, DataExchangeImportMode.Insert, actorId)
        );

        res.ConfirmedNewCount.Should().Be(550);
        res.Outcomes.Should().OnlyContain(o => o.Success && o.WasCreated);
        (await db.AttendanceRecords.CountAsync()).Should().Be(550);

        // 550 rows split into 2 batches (500 + 50): scope resolver called only TWICE total, never 550 times!
        await scopeResolver
            .Received(2)
            .HasTenantWideScopeAsync(
                tenantId,
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            );
        await scopeResolver
            .Received(2)
            .GetAccessibleBranchIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                HrmsBranchScopeHelper.BranchOverridePermission,
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Security_FailsClosedWhenUnauthenticatedOrFieldRestricted()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var actor = CreateActor(tenantId, actorId, isSystemProtected: false);
        var scopeResolver = CreateTenantWideScopeResolver(tenantId);
        await using var db = CreateDb(actor);

        db.StaffMembers.Add(
            new StaffMember
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EmployeeCode = "EMP-SEC-01",
                FirstName = "Heba",
                LastName = "Adel",
                IsActive = true,
            }
        );
        await db.SaveChangesAsync();

        // 1. Null user/scope fails closed on import and export
        var unauthProvider = new HrmsAttendanceDataExchangeProvider(db);
        var deniedImport = await unauthProvider.ExecuteChunkAsync(
            [MakeRow(2, "EMP-SEC-01", "2026-06-01", "08:00", "16:00")],
            CreateContext(tenantId, DataExchangeImportMode.Insert, actorId)
        );
        deniedImport.Outcomes.Should().ContainSingle(o => !o.Success && o.ErrorCode == "FORBIDDEN");

        var deniedExport = new List<IReadOnlyDictionary<string, string?>>();
        await foreach (
            var row in unauthProvider.ExportRowsAsync(
                new DataExchangeExportQuery(
                    tenantId,
                    null,
                    null,
                    null,
                    new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                )
            )
        )
        {
            deniedExport.Add(row);
        }
        deniedExport.Should().BeEmpty();

        // 2. FLS restricts writing Notes on import and reading Notes on export
        var fls = Substitute.For<IRestrictedFieldsResolver>();
        fls.GetRestrictedFieldsAsync("attendance-records", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Notes" });

        var flsProvider = new HrmsAttendanceDataExchangeProvider(
            db,
            actor,
            scopeResolver,
            CreateIdEncryption(),
            fls
        );
        var flsRes = await flsProvider.ExecuteChunkAsync(
            [MakeRow(2, "EMP-SEC-01", "2026-06-01", "08:00", "16:00", notes: "Secret note")],
            CreateContext(tenantId, DataExchangeImportMode.Insert, actorId)
        );
        flsRes.Outcomes[0].Success.Should().BeFalse();
        flsRes.Outcomes[0].ErrorCode.Should().Be("FIELD_RESTRICTED");
    }

    [Fact]
    public async Task Evidence_GeneratesValidatedSaxRejectedWorkbook_AndRoundTripCsvWithFormulaGuard()
    {
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var actor = CreateActor(tenantId, actorId);
        var scopeResolver = CreateTenantWideScopeResolver(tenantId);
        var idEncryption = CreateIdEncryption();
        await using var db = CreateDb(actor);

        var staff1 = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EmployeeCode = "EMP-000001",
            FullName = "أحمد حسن",
            FirstName = "Ahmed",
            LastName = "Hassan",
            IsActive = true,
        };
        var staff2 = new StaffMember
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            EmployeeCode = "EMP-000002",
            FullName = "منى إبراهيم",
            FirstName = "Mona",
            LastName = "Ibrahim",
            IsActive = true,
        };
        var dayShift = new ShiftTemplate
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Code = "SH-MORNING",
            Name = "Morning Shift",
            StartTime = new TimeSpan(8, 30, 0),
            EndTime = new TimeSpan(16, 30, 0),
            IsOvernight = false,
            DurationHours = 8m,
            IsActive = true,
        };
        var closedPeriod = new PayrollPeriod
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Year = 2026,
            Month = 5,
            StartDate = new DateOnly(2026, 5, 1),
            EndDate = new DateOnly(2026, 5, 31),
            Name = "May 2026 Closed",
            Status = PayrollPeriodStatus.Closed,
        };
        var manuallyCorrected = new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            StaffMemberId = staff2.Id,
            Date = new DateOnly(2026, 6, 2),
            CheckInTime = new DateTimeOffset(2026, 6, 2, 9, 0, 0, TimeSpan.Zero),
            CheckOutTime = new DateTimeOffset(2026, 6, 2, 18, 0, 0, TimeSpan.Zero),
            TotalWorkedHours = 9.00m,
            IsManuallyCorrected = true,
            Source = AttendanceSource.Manual,
            Status = AttendanceStatus.Present,
            Notes = "Manual HR override",
        };
        db.StaffMembers.AddRange(staff1, staff2);
        db.ShiftTemplates.Add(dayShift);
        db.PayrollPeriods.Add(closedPeriod);
        db.AttendanceRecords.Add(manuallyCorrected);
        await db.SaveChangesAsync();

        var provider = new HrmsAttendanceDataExchangeProvider(
            db,
            actor,
            scopeResolver,
            idEncryption
        );
        var streamEngine = new SpreadsheetStreamEngine();

        // Mixed batch: 2 valid rows (including formula-prefixed note to prove CWE-1236 neutralization)
        // + 4 rejected rows (closed payroll period, manually corrected protection, swapped shift times, unknown staff)
        var mixedRows = new[]
        {
            MakeRow(
                2,
                "EMP-000001",
                "2026-06-01",
                "08:30",
                "16:30",
                "UTC",
                "SH-MORNING",
                "BIO-001",
                "=CMD|' /C calc'!A0"
            ),
            MakeRow(
                3,
                "EMP-000002",
                "2026-06-01",
                "08:45",
                "17:15",
                "UTC",
                "SH-MORNING",
                "BIO-002",
                "حضور صباحي منتظم"
            ),
            MakeRow(
                4,
                "EMP-000001",
                "2026-05-20",
                "08:30",
                "16:30",
                "UTC",
                "SH-MORNING",
                "BIO-003"
            ),
            MakeRow(
                5,
                "EMP-000002",
                "2026-06-02",
                "08:00",
                "15:00",
                "UTC",
                "SH-MORNING",
                "BIO-004"
            ),
            MakeRow(
                6,
                "EMP-000001",
                "2026-06-03",
                "17:00",
                "08:00",
                "UTC",
                "SH-MORNING",
                "BIO-005"
            ),
            MakeRow(
                7,
                "EMP-999999",
                "2026-06-04",
                "08:30",
                "16:30",
                "UTC",
                "SH-MORNING",
                "BIO-006"
            ),
        };

        var chunkRes = await provider.ExecuteChunkAsync(
            mixedRows,
            CreateContext(tenantId, DataExchangeImportMode.Upsert, actorId)
        );
        chunkRes.ConfirmedNewCount.Should().Be(2);
        chunkRes.Outcomes.Count(o => !o.Success).Should().Be(4);

        // 1. Write SAX Rejected Workbook (.xlsx) & validate with OpenXmlValidator (0 errors)
        var rejectedSpecs = mixedRows
            .Zip(chunkRes.Outcomes)
            .Where(pair => !pair.Second.Success)
            .Select(pair => new RejectedWorkbookRow(
                pair.First.RowNumber,
                pair.Second.ErrorCode ?? "ERROR",
                pair.Second.ErrorColumn ?? "*",
                pair.Second.ErrorMessage ?? "Rejected",
                null,
                pair.First.Values
            ))
            .ToList();

        string[] headers =
        [
            "EmployeeCode",
            "Date",
            "CheckInTime",
            "CheckOutTime",
            "Timezone",
            "ShiftCode",
            "ExternalRowKey",
            "Notes",
        ];

        using var rejectedMs = new MemoryStream();
        await streamEngine.WriteRejectedWorkbookAsync(
            rejectedMs,
            [new RejectedWorkbookSheetSpec("Attendance", "hrms.attendance", headers, rejectedSpecs)]
        );
        rejectedMs.Position = 0;
        using (var openDoc = SpreadsheetDocument.Open(rejectedMs, false))
        {
            var validator = new OpenXmlValidator();
            var errs = validator.Validate(openDoc).ToList();
            errs.Should().BeEmpty("SAX rejected workbook must have zero OpenXML validation errors");
        }

        var evidenceDir = ResolveOptionalEvidenceDir();
        if (evidenceDir is not null)
        {
            Directory.CreateDirectory(evidenceDir);
            var rejectedPath = Path.Combine(evidenceDir, "hrms-attendance-rejected-sample.xlsx");
            await File.WriteAllBytesAsync(rejectedPath, rejectedMs.ToArray());
        }

        // 2. Export records to CSV (UTF-8 BOM + CsvFormulaGuard) and round-trip re-import
        var descriptor = await provider.GetDescriptorAsync(tenantId);
        var exportQuery = new DataExchangeExportQuery(
            tenantId,
            null,
            null,
            null,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        );

        using var csvMs = new MemoryStream();
        await streamEngine.WriteDataWorkbookAsync(
            csvMs,
            SpreadsheetFormat.Csv,
            "Attendance Records",
            descriptor.Columns,
            provider.ExportRowsAsync(exportQuery),
            includeArabicHeaders: false
        );

        var csvBytes = csvMs.ToArray();
        // UTF-8 BOM check
        csvBytes.Take(3).Should().Equal(new byte[] { 0xEF, 0xBB, 0xBF });
        var csvText = Encoding.UTF8.GetString(csvBytes);
        csvText.Should().Contain("'=CMD|");
        csvText.Should().NotContain(staff1.Id.ToString("D"));
        csvText.Should().NotContain(manuallyCorrected.Id.ToString("D"));

        if (evidenceDir is not null)
        {
            var roundTripCsvPath = Path.Combine(
                evidenceDir,
                "hrms-attendance-roundtrip-sample.csv"
            );
            await File.WriteAllBytesAsync(roundTripCsvPath, csvBytes);
        }

        // Read back via SpreadsheetStreamEngine.ReadRowsAsync and re-import into a fresh tenant DB
        csvMs.Position = 0;
        var reimportPayloads = new List<DataExchangeRowPayload>();
        await foreach (var row in streamEngine.ReadRowsAsync(csvMs, "roundtrip.csv", null))
        {
            // Map DisplayNameEn headers back to column Keys just like DataExchangeOrchestrator
            var mapped = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            foreach (var col in descriptor.Columns)
            {
                if (
                    col.IsMappable
                    && !col.IsAutoGenerated
                    && row.Cells.TryGetValue(col.DisplayNameEn, out var val)
                )
                {
                    mapped[col.Key] = val;
                }
            }
            reimportPayloads.Add(
                new DataExchangeRowPayload(
                    row.SheetName,
                    row.RowNumber,
                    null,
                    mapped,
                    new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
                )
            );
        }

        await using var targetDb = CreateDb(actor);
        targetDb.StaffMembers.AddRange(
            new StaffMember
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EmployeeCode = "EMP-000001",
                FullName = "أحمد حسن",
                FirstName = "Ahmed",
                LastName = "Hassan",
                IsActive = true,
            },
            new StaffMember
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EmployeeCode = "EMP-000002",
                FullName = "منى إبراهيم",
                FirstName = "Mona",
                LastName = "Ibrahim",
                IsActive = true,
            }
        );
        targetDb.ShiftTemplates.Add(
            new ShiftTemplate
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Code = "SH-MORNING",
                Name = "Morning Shift",
                StartTime = new TimeSpan(8, 30, 0),
                EndTime = new TimeSpan(16, 30, 0),
                IsOvernight = false,
                DurationHours = 8m,
                IsActive = true,
            }
        );
        await targetDb.SaveChangesAsync();

        var targetProvider = new HrmsAttendanceDataExchangeProvider(
            targetDb,
            actor,
            scopeResolver,
            idEncryption
        );
        var reimportRes = await targetProvider.ExecuteChunkAsync(
            reimportPayloads,
            CreateContext(tenantId, DataExchangeImportMode.Upsert, actorId)
        );
        reimportRes.ConfirmedNewCount.Should().Be(3);
        reimportRes.Outcomes.Should().OnlyContain(o => o.Success);

        var reimportedMorning = await targetDb
            .AttendanceRecords.Include(r => r.StaffMember)
            .FirstAsync(r =>
                r.StaffMember.EmployeeCode == "EMP-000002" && r.Date == new DateOnly(2026, 6, 1)
            );
        reimportedMorning.Notes.Should().Be("حضور صباحي منتظم");
        reimportedMorning.TotalWorkedHours.Should().Be(8.50m);
        reimportedMorning.LateMinutes.Should().Be(15);
    }
}
