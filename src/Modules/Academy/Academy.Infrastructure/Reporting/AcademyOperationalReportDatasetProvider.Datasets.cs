using System.Globalization;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Core.Application.Documents;
using Microsoft.EntityFrameworkCore;

namespace Academy.Infrastructure.Reporting;

public sealed partial class AcademyOperationalReportDatasetProvider
{
    private const int BatchSize = 500;

    private async Task<List<ProgramOffering>> LoadAccessibleOfferingsAsync(
        Guid tenantId,
        Guid? branchId,
        Guid? programId,
        Guid? seasonId,
        CancellationToken ct
    )
    {
        IReadOnlyList<ProgramOffering> allOfferings = _dbContext is not null
            ? await _dbContext
                .Offerings.AsNoTracking()
                .Where(o => o.TenantId == tenantId && !o.IsDeleted)
                .ToListAsync(ct)
            : await _offeringRepository.FindAsync(o => o.TenantId == tenantId && !o.IsDeleted, ct);

        List<ProgramOffering> accessible;
        if (_currentUser.IsSystemProtectedAdmin)
        {
            accessible = [.. allOfferings];
        }
        else
        {
            var candidateBranches = allOfferings.Select(o => o.BranchId).Distinct().ToList();
            var allowedBranches =
                candidateBranches.Count == 0
                    ? new HashSet<Guid>()
                    : (
                        await _scopeResolver.GetAccessibleBranchIdsAsync(
                            tenantId,
                            candidateBranches,
                            "branches.scope-override",
                            ct
                        )
                    ).ToHashSet();
            accessible = allOfferings.Where(o => allowedBranches.Contains(o.BranchId)).ToList();
        }

        if (branchId.HasValue && branchId.Value != Guid.Empty)
            accessible = accessible.Where(o => o.BranchId == branchId.Value).ToList();
        if (programId.HasValue && programId.Value != Guid.Empty)
            accessible = accessible.Where(o => o.ProgramId == programId.Value).ToList();
        if (seasonId.HasValue && seasonId.Value != Guid.Empty)
            accessible = accessible.Where(o => o.SeasonId == seasonId.Value).ToList();

        return accessible;
    }

    private async Task<Dictionary<Guid, AcademyProgram>> LoadProgramsAsync(
        Guid tenantId,
        IReadOnlyList<ProgramOffering> offerings,
        CancellationToken ct
    )
    {
        var programIds = offerings.Select(o => o.ProgramId).Distinct().ToHashSet();
        if (programIds.Count == 0)
            return [];

        IReadOnlyList<AcademyProgram> programs = _dbContext is not null
            ? await _dbContext
                .Programs.AsNoTracking()
                .Where(p => p.TenantId == tenantId && !p.IsDeleted && programIds.Contains(p.Id))
                .ToListAsync(ct)
            : await _programRepository.FindAsync(
                p => p.TenantId == tenantId && !p.IsDeleted && programIds.Contains(p.Id),
                ct
            );

        return programs.ToDictionary(p => p.Id);
    }

    private async Task<ReportTableSection> BuildAthletesSectionAsync(
        Guid tenantId,
        HashSet<Guid> offeringIds,
        IReadOnlySet<Guid>? assignedAthleteIds,
        IReadOnlySet<string> restricted,
        int maxRows,
        bool isAr,
        CancellationToken ct
    )
    {
        bool IsRestricted(string f) => restricted.Contains(f);

        IReadOnlyList<ReportColumnSpec> cols =
        [
            Col("AthleteId", "AthleteId", "معرف الرياضي", ReportColumnKind.Text, 1.2f, bold: true),
            Col("FirstNameEn", "FirstNameEn", "الاسم الأول (EN)"),
            Col("LastNameEn", "LastNameEn", "اسم العائلة (EN)"),
            Col("FirstNameAr", "FirstNameAr", "الاسم الأول (AR)"),
            Col("LastNameAr", "LastNameAr", "اسم العائلة (AR)"),
            Col("Gender", "Gender", "الجنس", ReportColumnKind.Text, 0.7f),
            Col(
                "YearOfBirth",
                "YearOfBirth",
                "سنة الميلاد",
                ReportColumnKind.Number,
                0.8f,
                right: true
            ),
            Col(
                "MedicalClearance",
                "MedicalClearance",
                "التصريح الطبي",
                ReportColumnKind.StatusBadge
            ),
            Col("Status", "Status", "الحالة", ReportColumnKind.StatusBadge),
        ];

        var rows = new List<IReadOnlyDictionary<string, string?>>();
        if (offeringIds.Count == 0)
        {
            return new ReportTableSection(
                isAr ? "بيانات الرياضيين" : "Athletes Operational Dataset",
                cols,
                rows
            );
        }

        var seenAthletes = new HashSet<Guid>();
        if (_dbContext is not null)
        {
            DateTime? lastCreatedAt = null;
            Guid? lastId = null;
            while (rows.Count < maxRows)
            {
                var q = _dbContext
                    .Enrollments.AsNoTracking()
                    .Where(e =>
                        e.TenantId == tenantId && !e.IsDeleted && offeringIds.Contains(e.OfferingId)
                    );
                if (assignedAthleteIds is not null)
                    q = q.Where(e => assignedAthleteIds.Contains(e.AthleteId));

                if (lastCreatedAt.HasValue && lastId.HasValue)
                {
                    var cDate = lastCreatedAt.Value;
                    var cId = lastId.Value;
                    q = q.Where(e =>
                        e.CreatedAt < cDate || (e.CreatedAt == cDate && e.Id.CompareTo(cId) > 0)
                    );
                }

                var batch = await q.OrderByDescending(e => e.CreatedAt)
                    .ThenBy(e => e.Id)
                    .Take(BatchSize)
                    .Select(e => new
                    {
                        e.Id,
                        e.CreatedAt,
                        e.AthleteId,
                    })
                    .ToListAsync(ct);

                if (batch.Count == 0)
                    break;

                var batchAthleteIds = batch
                    .Select(b => b.AthleteId)
                    .Where(id => seenAthletes.Add(id))
                    .Take(maxRows - rows.Count)
                    .ToHashSet();

                if (batchAthleteIds.Count > 0)
                {
                    var athletes = await _dbContext
                        .Athletes.AsNoTracking()
                        .Where(a =>
                            a.TenantId == tenantId && !a.IsDeleted && batchAthleteIds.Contains(a.Id)
                        )
                        .ToListAsync(ct);

                    foreach (var a in athletes)
                    {
                        if (rows.Count >= maxRows)
                            break;
                        rows.Add(MapAthleteRow(a, IsRestricted));
                    }
                }

                lastCreatedAt = batch[^1].CreatedAt;
                lastId = batch[^1].Id;
                if (batch.Count < BatchSize)
                    break;
            }
        }
        else
        {
            var enrollments = await _enrollmentRepository.FindAsync(
                e => e.TenantId == tenantId && !e.IsDeleted && offeringIds.Contains(e.OfferingId),
                ct
            );
            if (assignedAthleteIds is not null)
                enrollments = enrollments
                    .Where(e => assignedAthleteIds.Contains(e.AthleteId))
                    .ToList();

            var athleteIds = enrollments
                .Select(e => e.AthleteId)
                .Distinct()
                .Take(maxRows)
                .ToHashSet();
            var athletes = await _athleteRepository.FindAsync(
                a => a.TenantId == tenantId && !a.IsDeleted && athleteIds.Contains(a.Id),
                ct
            );

            foreach (var a in athletes.Take(maxRows))
                rows.Add(MapAthleteRow(a, IsRestricted));
        }

        return new ReportTableSection(
            isAr ? "بيانات الرياضيين" : "Athletes Operational Dataset",
            cols,
            rows
        );
    }

    private Dictionary<string, string?> MapAthleteRow(
        AcademyAthlete a,
        Func<string, bool> isRestricted
    ) =>
        // Strict Youth Safeguarding: NO guardian phone numbers, email addresses, national ID, or medical notes
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["AthleteId"] = Clean(_idEncryption.Encrypt(a.Id)),
            ["FirstNameEn"] = Clean(isRestricted("firstNameEn") ? "[REDACTED]" : a.FirstNameEn),
            ["LastNameEn"] = Clean(isRestricted("lastNameEn") ? "[REDACTED]" : a.LastNameEn),
            ["FirstNameAr"] = Clean(isRestricted("firstNameAr") ? "[REDACTED]" : a.FirstNameAr),
            ["LastNameAr"] = Clean(isRestricted("lastNameAr") ? "[REDACTED]" : a.LastNameAr),
            ["Gender"] = Clean(isRestricted("gender") ? "[REDACTED]" : a.Gender),
            ["YearOfBirth"] =
                isRestricted("dateOfBirth") || isRestricted("yearOfBirth")
                    ? "[REDACTED]"
                    : a.DateOfBirth.Year.ToString(CultureInfo.InvariantCulture),
            ["MedicalClearance"] = Clean(
                isRestricted("medicalClearanceSigned")
                    ? "[REDACTED]"
                    : (a.MedicalClearanceSigned ? "Signed" : "Pending")
            ),
            ["Status"] = Clean(isRestricted("status") ? "[REDACTED]" : a.Status),
        };

    private async Task<ReportTableSection> BuildGroupsSectionAsync(
        Guid tenantId,
        HashSet<Guid> offeringIds,
        Dictionary<Guid, ProgramOffering> offeringLookup,
        HashSet<Guid>? assignedGroupIds,
        IReadOnlySet<string> restricted,
        int maxRows,
        bool isAr,
        CancellationToken ct
    )
    {
        bool IsRestricted(string f) => restricted.Contains(f);

        IReadOnlyList<ReportColumnSpec> cols =
        [
            Col("GroupId", "GroupId", "معرف المجموعة", ReportColumnKind.Text, 1.2f, bold: true),
            Col("GroupNameEn", "GroupNameEn", "اسم المجموعة (EN)"),
            Col("GroupNameAr", "GroupNameAr", "اسم المجموعة (AR)"),
            Col("OfferingName", "OfferingName", "العرض"),
            Col("BranchId", "BranchId", "معرف الفرع"),
            Col("MinCapacity", "MinCapacity", "الحد الأدنى", ReportColumnKind.Number, 0.7f, true),
            Col("MaxCapacity", "MaxCapacity", "الحد الأقصى", ReportColumnKind.Number, 0.7f, true),
            Col(
                "ActiveMembers",
                "ActiveMembers",
                "الأعضاء النشطون",
                ReportColumnKind.Number,
                0.8f,
                true
            ),
            Col(
                "FillRatePercent",
                "FillRatePercent",
                "نسبة الامتلاء %",
                ReportColumnKind.Percent,
                0.8f,
                true
            ),
            Col("Status", "Status", "الحالة", ReportColumnKind.StatusBadge),
        ];

        var rows = new List<IReadOnlyDictionary<string, string?>>();
        if (offeringIds.Count == 0)
            return new ReportTableSection(
                isAr ? "المجموعات التدريبية" : "Training Groups Operational Dataset",
                cols,
                rows
            );

        if (_dbContext is not null)
        {
            DateTime? lastCreatedAt = null;
            Guid? lastId = null;
            while (rows.Count < maxRows)
            {
                var q = _dbContext
                    .TrainingGroups.AsNoTracking()
                    .Where(g =>
                        g.TenantId == tenantId && !g.IsDeleted && offeringIds.Contains(g.OfferingId)
                    );
                if (assignedGroupIds is not null)
                    q = q.Where(g => assignedGroupIds.Contains(g.Id));

                if (lastCreatedAt.HasValue && lastId.HasValue)
                {
                    var cDate = lastCreatedAt.Value;
                    var cId = lastId.Value;
                    q = q.Where(g =>
                        g.CreatedAt < cDate || (g.CreatedAt == cDate && g.Id.CompareTo(cId) > 0)
                    );
                }

                var take = Math.Min(BatchSize, maxRows - rows.Count);
                var batch = await q.OrderByDescending(g => g.CreatedAt)
                    .ThenBy(g => g.Id)
                    .Take(take)
                    .ToListAsync(ct);

                if (batch.Count == 0)
                    break;

                var batchGroupIds = batch.Select(g => g.Id).ToHashSet();
                var memberCounts = await _dbContext
                    .GroupMemberships.AsNoTracking()
                    .Where(m =>
                        m.TenantId == tenantId
                        && !m.IsDeleted
                        && batchGroupIds.Contains(m.GroupId)
                        && m.Status == GroupMembershipStatus.Active
                    )
                    .GroupBy(m => m.GroupId)
                    .Select(g => new { g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

                foreach (var g in batch)
                    rows.Add(MapGroupRow(g, offeringLookup, memberCounts, IsRestricted));

                lastCreatedAt = batch[^1].CreatedAt;
                lastId = batch[^1].Id;
                if (batch.Count < take)
                    break;
            }
        }
        else
        {
            var groups = (
                await _groupRepository.FindAsync(
                    g =>
                        g.TenantId == tenantId
                        && !g.IsDeleted
                        && offeringIds.Contains(g.OfferingId),
                    ct
                )
            )
                .Where(g => assignedGroupIds is null || assignedGroupIds.Contains(g.Id))
                .Take(maxRows)
                .ToList();

            var groupIds = groups.Select(g => g.Id).ToHashSet();
            var memberships = await _membershipRepository.FindAsync(
                m =>
                    m.TenantId == tenantId
                    && !m.IsDeleted
                    && groupIds.Contains(m.GroupId)
                    && m.Status == GroupMembershipStatus.Active,
                ct
            );
            var memberCounts = memberships
                .GroupBy(m => m.GroupId)
                .ToDictionary(g => g.Key, g => g.Count());

            foreach (var g in groups)
                rows.Add(MapGroupRow(g, offeringLookup, memberCounts, IsRestricted));
        }

        return new ReportTableSection(
            isAr ? "المجموعات التدريبية" : "Training Groups Operational Dataset",
            cols,
            rows
        );
    }

    private Dictionary<string, string?> MapGroupRow(
        TrainingGroup g,
        Dictionary<Guid, ProgramOffering> offeringLookup,
        Dictionary<Guid, int> memberCounts,
        Func<string, bool> isRestricted
    )
    {
        offeringLookup.TryGetValue(g.OfferingId, out var off);
        memberCounts.TryGetValue(g.Id, out var count);
        var fillRate =
            g.MaxCapacity > 0 ? Math.Round((decimal)count * 100m / g.MaxCapacity, 1) : 0m;

        return new(StringComparer.OrdinalIgnoreCase)
        {
            ["GroupId"] = Clean(_idEncryption.Encrypt(g.Id)),
            ["GroupNameEn"] = Clean(isRestricted("nameEn") ? "[REDACTED]" : g.NameEn),
            ["GroupNameAr"] = Clean(isRestricted("nameAr") ? "[REDACTED]" : g.NameAr),
            ["OfferingName"] = Clean(off?.NameEn ?? string.Empty),
            ["BranchId"] = Clean(
                off is not null ? _idEncryption.Encrypt(off.BranchId) : string.Empty
            ),
            ["MinCapacity"] = g.MinCapacity.ToString(CultureInfo.InvariantCulture),
            ["MaxCapacity"] = g.MaxCapacity.ToString(CultureInfo.InvariantCulture),
            ["ActiveMembers"] = count.ToString(CultureInfo.InvariantCulture),
            ["FillRatePercent"] = fillRate.ToString("F1", CultureInfo.InvariantCulture),
            ["Status"] = Clean(isRestricted("status") ? "[REDACTED]" : g.Status.ToString()),
        };
    }

    private async Task<ReportTableSection> BuildTrialsSectionAsync(
        Guid tenantId,
        HashSet<Guid> offeringIds,
        Dictionary<Guid, ProgramOffering> offeringLookup,
        IReadOnlySet<Guid>? assignedAthleteIds,
        IReadOnlySet<string> restricted,
        int maxRows,
        bool isAr,
        CancellationToken ct
    )
    {
        bool IsRestricted(string f) => restricted.Contains(f);

        IReadOnlyList<ReportColumnSpec> cols =
        [
            Col("TrialId", "TrialId", "معرف التجربة", ReportColumnKind.Text, 1.2f, bold: true),
            Col("AthleteId", "AthleteId", "معرف الرياضي", ReportColumnKind.Text, 1.2f),
            Col("OfferingName", "OfferingName", "العرض"),
            Col("Status", "Status", "الحالة", ReportColumnKind.StatusBadge),
            Col("CreatedAt", "CreatedAt", "تاريخ الإنشاء", ReportColumnKind.DateTime),
        ];

        var rows = new List<IReadOnlyDictionary<string, string?>>();
        if (offeringIds.Count == 0)
            return new ReportTableSection(
                isAr ? "تجارب الأداء" : "Trials Operational Dataset",
                cols,
                rows
            );

        if (_dbContext is not null)
        {
            DateTime? lastCreatedAt = null;
            Guid? lastId = null;
            while (rows.Count < maxRows)
            {
                var q = _dbContext
                    .Trials.AsNoTracking()
                    .Where(t =>
                        t.TenantId == tenantId && !t.IsDeleted && offeringIds.Contains(t.OfferingId)
                    );
                if (assignedAthleteIds is not null)
                    q = q.Where(t => assignedAthleteIds.Contains(t.AthleteId));

                if (lastCreatedAt.HasValue && lastId.HasValue)
                {
                    var cDate = lastCreatedAt.Value;
                    var cId = lastId.Value;
                    q = q.Where(t =>
                        t.CreatedAt < cDate || (t.CreatedAt == cDate && t.Id.CompareTo(cId) > 0)
                    );
                }

                var take = Math.Min(BatchSize, maxRows - rows.Count);
                var batch = await q.OrderByDescending(t => t.CreatedAt)
                    .ThenBy(t => t.Id)
                    .Take(take)
                    .ToListAsync(ct);

                if (batch.Count == 0)
                    break;

                foreach (var t in batch)
                    rows.Add(MapTrialRow(t, offeringLookup, IsRestricted));

                lastCreatedAt = batch[^1].CreatedAt;
                lastId = batch[^1].Id;
                if (batch.Count < take)
                    break;
            }
        }
        else
        {
            var trials = (
                await _trialRepository.FindAsync(
                    t =>
                        t.TenantId == tenantId
                        && !t.IsDeleted
                        && offeringIds.Contains(t.OfferingId),
                    ct
                )
            )
                .Where(t => assignedAthleteIds is null || assignedAthleteIds.Contains(t.AthleteId))
                .Take(maxRows)
                .ToList();

            foreach (var t in trials)
                rows.Add(MapTrialRow(t, offeringLookup, IsRestricted));
        }

        return new ReportTableSection(
            isAr ? "تجارب الأداء" : "Trials Operational Dataset",
            cols,
            rows
        );
    }

    private Dictionary<string, string?> MapTrialRow(
        AcademyTrial t,
        Dictionary<Guid, ProgramOffering> offeringLookup,
        Func<string, bool> isRestricted
    )
    {
        offeringLookup.TryGetValue(t.OfferingId, out var off);
        return new(StringComparer.OrdinalIgnoreCase)
        {
            ["TrialId"] = Clean(_idEncryption.Encrypt(t.Id)),
            ["AthleteId"] = Clean(_idEncryption.Encrypt(t.AthleteId)),
            ["OfferingName"] = Clean(off?.NameEn ?? string.Empty),
            ["Status"] = Clean(isRestricted("status") ? "[REDACTED]" : t.Status.ToString()),
            ["CreatedAt"] = t.CreatedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        };
    }

    private async Task<ReportTableSection> BuildEnrollmentsSectionAsync(
        Guid tenantId,
        HashSet<Guid> offeringIds,
        Dictionary<Guid, ProgramOffering> offeringLookup,
        Dictionary<Guid, AcademyProgram> programs,
        IReadOnlySet<Guid>? assignedAthleteIds,
        IReadOnlySet<string> restricted,
        int maxRows,
        bool isAr,
        CancellationToken ct
    )
    {
        bool IsRestricted(string f) => restricted.Contains(f);

        IReadOnlyList<ReportColumnSpec> cols =
        [
            Col(
                "EnrollmentId",
                "EnrollmentId",
                "معرف التسجيل",
                ReportColumnKind.Text,
                1.2f,
                bold: true
            ),
            Col("AthleteId", "AthleteId", "معرف الرياضي", ReportColumnKind.Text, 1.2f),
            Col("ProgramName", "ProgramName", "البرنامج"),
            Col("OfferingName", "OfferingName", "العرض"),
            Col("EnrollmentDate", "EnrollmentDate", "تاريخ التسجيل", ReportColumnKind.Date),
            Col(
                "EnrollmentStatus",
                "EnrollmentStatus",
                "حالة التسجيل",
                ReportColumnKind.StatusBadge
            ),
            Col("BillingStatus", "BillingStatus", "حالة الفوترة", ReportColumnKind.StatusBadge),
            Col("Currency", "Currency", "العملة", ReportColumnKind.Text, 0.6f),
            Col(
                "PriceAmount",
                "PriceAmount",
                "المبلغ",
                ReportColumnKind.Currency,
                0.9f,
                right: true
            ),
        ];

        var rows = new List<IReadOnlyDictionary<string, string?>>();
        if (offeringIds.Count == 0)
            return new ReportTableSection(
                isAr ? "التسجيلات" : "Enrollments Operational Dataset",
                cols,
                rows
            );

        if (_dbContext is not null)
        {
            DateTime? lastCreatedAt = null;
            Guid? lastId = null;
            while (rows.Count < maxRows)
            {
                var q = _dbContext
                    .Enrollments.AsNoTracking()
                    .Where(e =>
                        e.TenantId == tenantId && !e.IsDeleted && offeringIds.Contains(e.OfferingId)
                    );
                if (assignedAthleteIds is not null)
                    q = q.Where(e => assignedAthleteIds.Contains(e.AthleteId));

                if (lastCreatedAt.HasValue && lastId.HasValue)
                {
                    var cDate = lastCreatedAt.Value;
                    var cId = lastId.Value;
                    q = q.Where(e =>
                        e.CreatedAt < cDate || (e.CreatedAt == cDate && e.Id.CompareTo(cId) > 0)
                    );
                }

                var take = Math.Min(BatchSize, maxRows - rows.Count);
                var batch = await q.OrderByDescending(e => e.CreatedAt)
                    .ThenBy(e => e.Id)
                    .Take(take)
                    .ToListAsync(ct);

                if (batch.Count == 0)
                    break;

                foreach (var e in batch)
                    rows.Add(MapEnrollmentRow(e, offeringLookup, programs, IsRestricted));

                lastCreatedAt = batch[^1].CreatedAt;
                lastId = batch[^1].Id;
                if (batch.Count < take)
                    break;
            }
        }
        else
        {
            var enrollments = (
                await _enrollmentRepository.FindAsync(
                    e =>
                        e.TenantId == tenantId
                        && !e.IsDeleted
                        && offeringIds.Contains(e.OfferingId),
                    ct
                )
            )
                .Where(e => assignedAthleteIds is null || assignedAthleteIds.Contains(e.AthleteId))
                .Take(maxRows)
                .ToList();

            foreach (var e in enrollments)
                rows.Add(MapEnrollmentRow(e, offeringLookup, programs, IsRestricted));
        }

        return new ReportTableSection(
            isAr ? "التسجيلات" : "Enrollments Operational Dataset",
            cols,
            rows
        );
    }

    private Dictionary<string, string?> MapEnrollmentRow(
        AcademyEnrollment e,
        Dictionary<Guid, ProgramOffering> offeringLookup,
        Dictionary<Guid, AcademyProgram> programs,
        Func<string, bool> isRestricted
    )
    {
        offeringLookup.TryGetValue(e.OfferingId, out var off);
        programs.TryGetValue(off?.ProgramId ?? Guid.Empty, out var prog);

        return new(StringComparer.OrdinalIgnoreCase)
        {
            ["EnrollmentId"] = Clean(_idEncryption.Encrypt(e.Id)),
            ["AthleteId"] = Clean(_idEncryption.Encrypt(e.AthleteId)),
            ["ProgramName"] = Clean(prog?.NameEn ?? string.Empty),
            ["OfferingName"] = Clean(off?.NameEn ?? string.Empty),
            ["EnrollmentDate"] = e.EnrollmentDate.ToString(
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture
            ),
            ["EnrollmentStatus"] = Clean(
                isRestricted("status") ? "[REDACTED]" : e.Status.ToString()
            ),
            ["BillingStatus"] = Clean(
                isRestricted("billingStatus") ? "[REDACTED]" : e.BillingStatus.ToString()
            ),
            ["Currency"] = Clean(isRestricted("priceCurrency") ? "[REDACTED]" : e.PriceCurrency),
            ["PriceAmount"] = isRestricted("priceAmount")
                ? "[REDACTED]"
                : e.PriceAmount.ToString("F2", CultureInfo.InvariantCulture),
        };
    }
}
