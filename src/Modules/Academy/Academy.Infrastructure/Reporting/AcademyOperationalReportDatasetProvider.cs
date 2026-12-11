using System.Globalization;
using Academy.Application.Abstractions;
using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Documents;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Academy.Infrastructure.Reporting;

/// <summary>
/// Sovereign Academy dataset provider for <c>academy.operational</c> (<c>athletes</c>,
/// <c>enrollments</c>, <c>groups</c>, <c>trials</c>). Enforces strict dataset allowlist,
/// per-dataset PBAC gates, operational branch scope, coach assignment boundaries,
/// encrypted external IDs, FLS &amp; youth safeguarding masking, and bounded
/// <c>AsNoTracking()</c> keyset batching with zero 1,000-row silent truncation.
/// </summary>
public sealed partial class AcademyOperationalReportDatasetProvider
    : IReportDatasetProvider,
        IAcademyOperationalReportDatasetBuilder
{
    public const string ReportKeyValue = "academy.operational";

    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<TrainingGroup> _groupRepository;
    private readonly IAcademyRepository<GroupMembership> _membershipRepository;
    private readonly IAcademyRepository<AcademyTrial> _trialRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly IAcademyAssignmentScopeGuard _assignmentScopeGuard;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly IIdEncryptionService _idEncryption;
    private readonly AcademyDbContext? _dbContext;

    public AcademyOperationalReportDatasetProvider(
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyRepository<AcademyProgram> programRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<TrainingGroup> groupRepository,
        IAcademyRepository<GroupMembership> membershipRepository,
        IAcademyRepository<AcademyTrial> trialRepository,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver,
        IAcademyAssignmentScopeGuard assignmentScopeGuard,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        IIdEncryptionService idEncryption,
        AcademyDbContext? dbContext = null
    )
    {
        _enrollmentRepository = enrollmentRepository;
        _offeringRepository = offeringRepository;
        _programRepository = programRepository;
        _athleteRepository = athleteRepository;
        _groupRepository = groupRepository;
        _membershipRepository = membershipRepository;
        _trialRepository = trialRepository;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
        _assignmentScopeGuard = assignmentScopeGuard;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _idEncryption = idEncryption;
        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public ReportDescriptor Descriptor { get; } =
        new(
            ReportKey: ReportKeyValue,
            OwningModule: "Academy",
            TitleEn: "Academy Operational Dataset Report",
            TitleAr: "تقرير البيانات التشغيلية للأكاديمية",
            DescriptionEn: "Branch-scoped, FLS-redacted operational report for Academy enrollments, athletes, training groups, and trials with youth safeguarding enforcement.",
            DescriptionAr: "تقرير تشغيلي معزول حسب الفرع ومقيد بالصلاحيات لتسجيلات الأكاديمية والرياضيين والمجموعات التدريبية وتجارب الأداء.",
            ArtifactClass: DocumentArtifactClass.OperationalReport,
            RequiredFeature: "Academy.Enabled",
            RequiredPermission: "academy-overview.view",
            SupportedFormats:
            [
                CoreDocumentFormat.Pdf,
                CoreDocumentFormat.Xlsx,
                CoreDocumentFormat.Csv,
            ],
            DefaultOrientation: DocumentOrientation.Landscape,
            EstimatedMaxSyncRows: 5_000
        );

    /// <inheritdoc />
    public Task<Result<ReportDocumentModel>> BuildDatasetAsync(
        ReportExecutionContext context,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(context);
        string? rawDs = null;
        var hasDatasetFilter =
            context.Filters is not null && context.Filters.TryGetValue("dataset", out rawDs);
        var dataset = hasDatasetFilter ? rawDs : "enrollments";

        return BuildInternalAsync(
            dataset,
            ResolveGuidFilter(context.Filters, "branchId"),
            ResolveGuidFilter(context.Filters, "programId"),
            ResolveGuidFilter(context.Filters, "seasonId"),
            context.Locale,
            context.MaxRows,
            context.FromUtc,
            context.ToUtc,
            context.TimeZoneId,
            context.Orientation,
            context.ScopeSummaryEn,
            context.ScopeSummaryAr,
            ct
        );
    }

    /// <inheritdoc />
    public Task<Result<ReportDocumentModel>> BuildAsync(
        string? dataset,
        Guid? branchId,
        Guid? programId,
        Guid? seasonId,
        string locale,
        CoreDocumentFormat format,
        CancellationToken ct = default
    ) =>
        BuildInternalAsync(
            dataset ?? string.Empty,
            branchId,
            programId,
            seasonId,
            locale,
            maxRows: 50_000,
            fromUtc: null,
            toUtc: null,
            timeZoneId: null,
            orientation: null,
            scopeSummaryEn: null,
            scopeSummaryAr: null,
            ct
        );

    private async Task<Result<ReportDocumentModel>> BuildInternalAsync(
        string? dataset,
        Guid? branchId,
        Guid? programId,
        Guid? seasonId,
        string locale,
        int maxRows,
        DateTime? fromUtc,
        DateTime? toUtc,
        string? timeZoneId,
        DocumentOrientation? orientation,
        string? scopeSummaryEn,
        string? scopeSummaryAr,
        CancellationToken ct
    )
    {
        var isAr =
            !string.IsNullOrWhiteSpace(locale)
            && locale.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase);

        if (_currentUser.TenantId is null || _currentUser.TenantId == Guid.Empty)
        {
            return Result.Failure<ReportDocumentModel>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var normalizedDataset = dataset?.Trim().ToLowerInvariant();

        if (normalizedDataset is not ("athletes" or "enrollments" or "groups" or "trials"))
        {
            return Result.Failure<ReportDocumentModel>(
                Error.Validation(
                    "Academy.Export.InvalidDataset",
                    "Dataset must be one of: athletes, enrollments, groups, trials."
                )
            );
        }

        var (requiredPermission, resourceName) = normalizedDataset switch
        {
            "athletes" => ("academy-athletes.view", "academy-athletes"),
            "groups" => ("academy-groups.view", "academy-groups"),
            "trials" => ("academy-trials.view", "academy-trials"),
            _ => ("academy-enrollments.view", "academy-enrollments"),
        };

        if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission(requiredPermission))
        {
            return Result.Failure<ReportDocumentModel>(
                Error.Forbidden(
                    $"Permission '{requiredPermission}' is required to export '{normalizedDataset}'."
                )
            );
        }

        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver is null)
        {
            return Result.Failure<ReportDocumentModel>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );
        }

        if (_idEncryption is null)
        {
            return Result.Failure<ReportDocumentModel>(
                Error.Forbidden("ID encryption service is required for operational exports.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (
            branchId.HasValue
            && branchId.Value != Guid.Empty
            && !_currentUser.IsSystemProtectedAdmin
            && !await _scopeResolver!.CanAccessBranchAsync(
                tenantId,
                branchId.Value,
                "branches.scope-override",
                ct
            )
        )
        {
            return Result.Failure<ReportDocumentModel>(
                Error.Forbidden("Access to export data for this branch is not authorized.")
            );
        }

        var accessibleOfferings = await LoadAccessibleOfferingsAsync(
            tenantId,
            branchId,
            programId,
            seasonId,
            ct
        );
        var offeringIds = accessibleOfferings.Select(o => o.Id).ToHashSet();
        var offeringLookup = accessibleOfferings.ToDictionary(o => o.Id);
        var programs = await LoadProgramsAsync(tenantId, accessibleOfferings, ct);

        var restrictedFields = _restrictedFieldsResolver is not null
            ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync(resourceName, ct)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        IReadOnlySet<Guid>? assignedAthleteIds = null;
        HashSet<Guid>? assignedGroupIds = null;
        var exportExpansion = string.Equals(
            normalizedDataset,
            "enrollments",
            StringComparison.OrdinalIgnoreCase
        )
            ? null
            : SessionAccessPolicy.ViewAll;

        if (
            !_currentUser.IsSystemProtectedAdmin
            && _assignmentScopeGuard is not null
            && _assignmentScopeGuard.IsAssignmentRestricted(
                requiredPermission,
                expansionPermission: exportExpansion
            )
        )
        {
            assignedAthleteIds = await _assignmentScopeGuard.GetAssignedAthleteIdsAsync(
                tenantId,
                ct
            );
            assignedGroupIds = (
                await _assignmentScopeGuard.GetAssignedGroupIdsAsync(tenantId, ct)
            ).ToHashSet();
        }

        var clampedMaxRows = Math.Max(1, maxRows);
        var section = normalizedDataset switch
        {
            "athletes" => await BuildAthletesSectionAsync(
                tenantId,
                offeringIds,
                assignedAthleteIds,
                restrictedFields,
                clampedMaxRows,
                isAr,
                ct
            ),
            "groups" => await BuildGroupsSectionAsync(
                tenantId,
                offeringIds,
                offeringLookup,
                assignedGroupIds,
                restrictedFields,
                clampedMaxRows,
                isAr,
                ct
            ),
            "trials" => await BuildTrialsSectionAsync(
                tenantId,
                offeringIds,
                offeringLookup,
                assignedAthleteIds,
                restrictedFields,
                clampedMaxRows,
                isAr,
                ct
            ),
            _ => await BuildEnrollmentsSectionAsync(
                tenantId,
                offeringIds,
                offeringLookup,
                programs,
                assignedAthleteIds,
                restrictedFields,
                clampedMaxRows,
                isAr,
                ct
            ),
        };

        var actorDisplay = !string.IsNullOrWhiteSpace(_currentUser.Username)
            ? _currentUser.Username
            : _currentUser.GetClaim("email");

        var datasetLabel = ResolveDatasetLabel(normalizedDataset, isAr);
        var kpis = new List<ReportKpiCard>
        {
            new(
                isAr ? "مجموعة البيانات" : "Dataset",
                datasetLabel,
                isAr ? "نطاق التصدير المعتمد" : "Authorized export scope",
                NexusDocumentPalette.InfoHex,
                true
            ),
            new(
                isAr ? "عدد السجلات المصدرة" : "Exported Rows",
                section.Rows.Count.ToString("N0", CultureInfo.InvariantCulture),
                isAr ? "ضمن حدود الصلاحية والفرع" : "Branch & FLS governed",
                NexusDocumentPalette.SuccessHex,
                section.Rows.Count > 0
            ),
            new(
                isAr ? "العروض المتاحة" : "Accessible Offerings",
                accessibleOfferings.Count.ToString("N0", CultureInfo.InvariantCulture),
                isAr ? "العروض ضمن نطاق الفرع" : "Offerings in branch scope",
                NexusDocumentPalette.LightAccentTextHex,
                true
            ),
        };

        var appliedFilters = new List<KeyValuePair<string, string>>
        {
            new(isAr ? "المجموعة" : "Dataset", datasetLabel),
        };
        if (branchId.HasValue)
            appliedFilters.Add(
                new(isAr ? "الفرع" : "Branch", _idEncryption.Encrypt(branchId.Value))
            );
        if (programId.HasValue)
            appliedFilters.Add(
                new(isAr ? "البرنامج" : "Program", _idEncryption.Encrypt(programId.Value))
            );
        if (seasonId.HasValue)
            appliedFilters.Add(
                new(isAr ? "الموسم" : "Season", _idEncryption.Encrypt(seasonId.Value))
            );

        return Result.Success(
            new ReportDocumentModel(
                ReportKey: Descriptor.ReportKey,
                ArtifactClass: Descriptor.ArtifactClass,
                Title: isAr
                    ? $"{Descriptor.TitleAr} — {datasetLabel}"
                    : $"{Descriptor.TitleEn} — {datasetLabel}",
                GeneratedAtUtc: DateTime.UtcNow,
                Subtitle: isAr
                    ? "تصدير تشغيلي محمي بسياسات حماية النشء وتقييد الحقول"
                    : "Governed operational export with youth safeguarding & FLS redaction",
                CategoryBadge: isAr ? "تشغيلي • الأكاديمية" : "OPERATIONAL • ACADEMY",
                ScopeBadgeLabel: ResolveScopeLabel(scopeSummaryEn, scopeSummaryAr, isAr),
                GeneratedByDisplay: actorDisplay,
                PeriodFromUtc: fromUtc,
                PeriodToUtc: toUtc,
                TimeZoneId: timeZoneId,
                AppliedFilters: appliedFilters,
                KpiCards: kpis,
                Charts: null,
                Sections: [section],
                Footnotes:
                [
                    isAr
                        ? "جميع المعرفات مشفرة ومحمية ضد حقن الصيغ في الجداول، مع تطبيق إخفاء بيانات القاصرين."
                        : "All identifiers are encrypted, text cells are neutralized against formula injection, and minor safeguarding masking is enforced.",
                ],
                Orientation: orientation ?? Descriptor.DefaultOrientation
            )
        );
    }

    private Guid? ResolveGuidFilter(IReadOnlyDictionary<string, string>? filters, string key)
    {
        if (
            filters is null
            || !filters.TryGetValue(key, out var raw)
            || string.IsNullOrWhiteSpace(raw)
        )
            return null;

        var decrypted = _idEncryption.TryDecrypt(raw.Trim());
        if (decrypted.HasValue && decrypted.Value != Guid.Empty)
            return decrypted.Value;

        return Guid.TryParse(raw.Trim(), out var parsed) && parsed != Guid.Empty ? parsed : null;
    }

    private string ResolveScopeLabel(string? scopeSummaryEn, string? scopeSummaryAr, bool isAr)
    {
        if (isAr)
        {
            if (!string.IsNullOrWhiteSpace(scopeSummaryAr))
                return scopeSummaryAr;
            return _currentUser.IsSystemProtectedAdmin
                ? "كافة فروع المستأجر"
                : "نطاق الأكاديمية المحدد";
        }

        if (!string.IsNullOrWhiteSpace(scopeSummaryEn))
            return scopeSummaryEn;
        return _currentUser.IsSystemProtectedAdmin
            ? "All Tenant Branches"
            : "Scoped Academy Access";
    }

    private static string ResolveDatasetLabel(string dataset, bool isAr) =>
        dataset switch
        {
            "athletes" => isAr ? "الرياضيون" : "Athletes",
            "groups" => isAr ? "المجموعات التدريبية" : "Training Groups",
            "trials" => isAr ? "تجارب الأداء" : "Trials",
            _ => isAr ? "التسجيلات" : "Enrollments",
        };

    private static string Clean(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;
        return CsvFormulaGuard.Neutralize(CsvFormulaGuard.StripBidiControls(value));
    }

    private static ReportColumnSpec Col(
        string key,
        string en,
        string ar,
        ReportColumnKind kind = ReportColumnKind.Text,
        float w = 1f,
        bool right = false,
        bool bold = false
    ) => new(key, en, ar, kind, RelativeWidth: w, AlignRight: right, IsBold: bold);
}
