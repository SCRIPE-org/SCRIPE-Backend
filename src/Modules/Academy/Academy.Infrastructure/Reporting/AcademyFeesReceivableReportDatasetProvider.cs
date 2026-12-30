using System.Globalization;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Queries;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Documents;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Academy.Infrastructure.Reporting;

/// <summary>
/// Sovereign Academy dataset provider for <c>academy.fees-receivable</c>, paging across all
/// Finance-reconciled receivables via <see cref="GetAcademyFeesReceivablesQuery"/> without
/// the legacy 100-row silent truncation. Enforces multi-resource FLS (<c>academy-enrollments</c> +
/// <c>academy-athletes</c>), encrypted IDs, currency isolation, and OWASP CSV neutralization.
/// </summary>
public sealed class AcademyFeesReceivableReportDatasetProvider
    : IReportDatasetProvider,
        IAcademyFeesReceivableReportDatasetBuilder
{
    public const string ReportKeyValue = "academy.fees-receivable";
    private const int QueryPageSize = 100;

    private readonly ISender _sender;
    private readonly ICurrentUser _currentUser;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly IIdEncryptionService _idEncryption;

    public AcademyFeesReceivableReportDatasetProvider(
        ISender sender,
        ICurrentUser currentUser,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        IIdEncryptionService idEncryption
    )
    {
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(currentUser);
        ArgumentNullException.ThrowIfNull(restrictedFieldsResolver);
        ArgumentNullException.ThrowIfNull(idEncryption);
        _sender = sender;
        _currentUser = currentUser;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _idEncryption = idEncryption;
    }

    /// <inheritdoc />
    public ReportDescriptor Descriptor { get; } =
        new(
            ReportKey: ReportKeyValue,
            OwningModule: "Academy",
            TitleEn: "Academy Fees & Receivables Report",
            TitleAr: "تقرير الرسوم والمستحقات المالية للأكاديمية",
            DescriptionEn: "Finance-reconciled Academy fees, invoiced totals, collections, overdue aging, and currency-isolated summaries with multi-resource FLS redaction.",
            DescriptionAr: "تقرير رسوم ومستحقات الأكاديمية المتطابق مع المالية، وإجماليات الفواتير والتحصيل والمتأخرات مع العزل الصارم للعملات.",
            ArtifactClass: DocumentArtifactClass.OperationalReport,
            RequiredFeature: "Academy.Enabled",
            RequiredPermission: "academy-enrollments.view",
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
        var branchId = ResolveGuidFilter(context.Filters, "branchId");
        var programId = ResolveGuidFilter(context.Filters, "programId");
        var offeringId = ResolveGuidFilter(context.Filters, "offeringId");
        var payerContactId = ResolveGuidFilter(context.Filters, "payerContactId");
        var billingStatus = TryGetFilter(context.Filters, "billingStatus");
        bool? overdueOnly =
            TryGetFilter(context.Filters, "overdueOnly") is { } ov
            && bool.TryParse(ov, out var parsedOverdue)
                ? parsedOverdue
                : null;
        var currencyCode = TryGetFilter(context.Filters, "currencyCode");

        return BuildInternalAsync(
            branchId,
            programId,
            offeringId,
            payerContactId,
            billingStatus,
            overdueOnly,
            currencyCode,
            context.Locale,
            context.RequestedFormat,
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
        Guid? branchId,
        Guid? programId,
        Guid? offeringId,
        Guid? payerContactId,
        string? billingStatus,
        bool? overdueOnly,
        string? currencyCode,
        string locale,
        CoreDocumentFormat format,
        CancellationToken ct = default
    ) =>
        BuildInternalAsync(
            branchId,
            programId,
            offeringId,
            payerContactId,
            billingStatus,
            overdueOnly,
            currencyCode,
            locale,
            format,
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
        Guid? branchId,
        Guid? programId,
        Guid? offeringId,
        Guid? payerContactId,
        string? billingStatus,
        bool? overdueOnly,
        string? currencyCode,
        string locale,
        CoreDocumentFormat format,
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

        var clampedMaxRows = Math.Max(1, maxRows);
        var allItems = new List<AcademyFeeReceivableItemDto>();
        IReadOnlyList<AcademyFeesSummaryByCurrencyDto> summaries = [];
        var asOfUtc = DateTime.UtcNow;
        var page = 1;

        while (allItems.Count < clampedMaxRows)
        {
            var pageResult = await _sender.Send(
                new GetAcademyFeesReceivablesQuery(
                    BranchId: branchId,
                    ProgramId: programId,
                    OfferingId: offeringId,
                    PayerContactId: payerContactId,
                    BillingStatus: billingStatus,
                    OverdueOnly: overdueOnly,
                    CurrencyCode: currencyCode,
                    Page: page,
                    PageSize: QueryPageSize
                ),
                ct
            );

            if (pageResult.IsFailure)
                return Result.Failure<ReportDocumentModel>(pageResult.Error);

            var payload = pageResult.Value;
            if (page == 1)
            {
                summaries = payload.Summaries;
                asOfUtc = payload.AsOfUtc;
            }

            if (payload.Items.Count == 0)
                break;

            var remaining = clampedMaxRows - allItems.Count;
            allItems.AddRange(payload.Items.Take(remaining));

            if (allItems.Count >= payload.TotalCount || payload.Items.Count < QueryPageSize)
                break;

            page++;
        }

        var enrollmentRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "academy-enrollments",
            ct
        );
        var athleteRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "academy-athletes",
            ct
        );
        var restricted = new HashSet<string>(
            enrollmentRestricted,
            StringComparer.OrdinalIgnoreCase
        );
        restricted.UnionWith(athleteRestricted);
        bool IsRestricted(string field) => restricted.Contains(field);

        var hideQuote = IsRestricted("quoteAmount") || IsRestricted("priceAmount");
        var hideTotals =
            IsRestricted("totalInvoicedAmount")
            || IsRestricted("paidAmount")
            || IsRestricted("outstandingAmount");
        var hideAthleteEn =
            IsRestricted("athleteNameEn")
            || IsRestricted("firstNameEn")
            || IsRestricted("lastNameEn");
        var hideAthleteAr =
            IsRestricted("athleteNameAr")
            || IsRestricted("firstNameAr")
            || IsRestricted("lastNameAr");
        var hideInvoiceRef = IsRestricted("financeInvoiceReference");

        var detailCols = BuildDetailColumns();
        var detailRows = allItems
            .Select(item =>
                (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["EnrollmentId"] = Clean(_idEncryption.Encrypt(item.EnrollmentId)),
                        ["AthleteNameEn"] = Clean(
                            hideAthleteEn ? "[REDACTED]" : (item.AthleteNameEn ?? string.Empty)
                        ),
                        ["AthleteNameAr"] = Clean(
                            hideAthleteAr ? "[REDACTED]" : (item.AthleteNameAr ?? string.Empty)
                        ),
                        ["Program"] = Clean(item.ProgramNameEn),
                        ["Offering"] = Clean(item.OfferingNameEn),
                        ["EnrollmentDate"] = item.EnrollmentDate.ToString(
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture
                        ),
                        ["EnrollmentStatus"] = Clean(
                            IsRestricted("status") ? "[REDACTED]" : item.EnrollmentStatus
                        ),
                        ["BillingStatus"] = Clean(
                            IsRestricted("billingStatus") ? "[REDACTED]" : item.BillingStatus
                        ),
                        ["QuoteAmount"] = hideQuote
                            ? "[REDACTED]"
                            : item.QuoteAmount.ToString("F2", CultureInfo.InvariantCulture),
                        ["Currency"] = Clean(item.PriceCurrency),
                        ["InvoiceReference"] = Clean(
                            hideInvoiceRef
                                ? "[REDACTED]"
                                : (item.FinanceInvoiceReference ?? "Unbilled")
                        ),
                        ["TotalInvoiced"] = hideTotals
                            ? "[REDACTED]"
                            : item.TotalInvoicedAmount.ToString("F2", CultureInfo.InvariantCulture),
                        ["PaidAmount"] = hideTotals
                            ? "[REDACTED]"
                            : item.PaidAmount.ToString("F2", CultureInfo.InvariantCulture),
                        ["OutstandingAmount"] = hideTotals
                            ? "[REDACTED]"
                            : item.OutstandingAmount.ToString("F2", CultureInfo.InvariantCulture),
                        ["IssuedAt"] = item.IssuedAtUtc?.ToString(
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture
                        ) ?? string.Empty,
                        ["DueAt"] = item.DueAtUtc?.ToString(
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture
                        ) ?? string.Empty,
                        ["IsOverdue"] = item.IsOverdue ? "Yes" : "No",
                        ["DaysOverdue"] = item.DaysOverdue.ToString(CultureInfo.InvariantCulture),
                    }
            )
            .ToList();

        var detailSection = new ReportTableSection(
            isAr ? "تفاصيل الرسوم والمستحقات" : "Fees & Receivables Ledger",
            detailCols,
            detailRows,
            EmptyMessage: isAr
                ? "لا توجد مستحقات ضمن الفلاتر المحددة"
                : "No receivables match the selected filters"
        );

        var sections = format is CoreDocumentFormat.Csv or CoreDocumentFormat.Tsv
            ? new[] { detailSection }
            : new[] { BuildCurrencySummarySection(summaries, hideTotals, isAr), detailSection };

        var actorDisplay = !string.IsNullOrWhiteSpace(_currentUser.Username)
            ? _currentUser.Username
            : _currentUser.GetClaim("email");

        return Result.Success(
            new ReportDocumentModel(
                ReportKey: Descriptor.ReportKey,
                ArtifactClass: Descriptor.ArtifactClass,
                Title: isAr ? Descriptor.TitleAr : Descriptor.TitleEn,
                GeneratedAtUtc: asOfUtc,
                Subtitle: isAr
                    ? "عزل صارم للعملات وتوافق كامل مع نظام المالية وتقييد الحقول"
                    : "Strict currency isolation, Finance SSoT reconciliation & multi-resource FLS",
                CategoryBadge: isAr ? "مالي • الأكاديمية" : "RECEIVABLES • ACADEMY",
                ScopeBadgeLabel: ResolveScopeLabel(scopeSummaryEn, scopeSummaryAr, isAr),
                GeneratedByDisplay: actorDisplay,
                PeriodFromUtc: fromUtc,
                PeriodToUtc: toUtc,
                TimeZoneId: timeZoneId,
                AppliedFilters: BuildAppliedFilters(
                    branchId,
                    billingStatus,
                    overdueOnly,
                    currencyCode,
                    isAr
                ),
                KpiCards: BuildKpiCards(summaries, allItems.Count, hideTotals, isAr),
                Charts: null,
                Sections: sections,
                Footnotes:
                [
                    isAr
                        ? "لا يتم جمع المبالغ عبر عملات مختلفة. جميع المعرفات مشفرة ومحمية ضد حقن الصيغ."
                        : "Monetary totals are strictly isolated per currency. All identifiers are encrypted and cells neutralized.",
                ],
                Orientation: orientation ?? Descriptor.DefaultOrientation
            )
        );
    }

    private static IReadOnlyList<ReportColumnSpec> BuildDetailColumns() =>
        [
            Col(
                "EnrollmentId",
                "EnrollmentId",
                "معرف التسجيل",
                ReportColumnKind.Text,
                1.1f,
                bold: true
            ),
            Col("AthleteNameEn", "AthleteNameEn", "اسم الرياضي (EN)", ReportColumnKind.Text, 1.2f),
            Col("AthleteNameAr", "AthleteNameAr", "اسم الرياضي (AR)", ReportColumnKind.Text, 1.2f),
            Col("Program", "Program", "البرنامج"),
            Col("Offering", "Offering", "العرض"),
            Col("EnrollmentDate", "EnrollmentDate", "تاريخ التسجيل", ReportColumnKind.Date),
            Col(
                "EnrollmentStatus",
                "EnrollmentStatus",
                "حالة التسجيل",
                ReportColumnKind.StatusBadge
            ),
            Col("BillingStatus", "BillingStatus", "حالة الفوترة", ReportColumnKind.StatusBadge),
            Col(
                "QuoteAmount",
                "QuoteAmount",
                "قيمة العرض",
                ReportColumnKind.Currency,
                0.9f,
                right: true
            ),
            Col("Currency", "Currency", "العملة", ReportColumnKind.Text, 0.6f),
            Col("InvoiceReference", "InvoiceReference", "مرجع الفاتورة"),
            Col(
                "TotalInvoiced",
                "TotalInvoiced",
                "المفوتر",
                ReportColumnKind.Currency,
                0.9f,
                right: true
            ),
            Col(
                "PaidAmount",
                "PaidAmount",
                "المدفوع",
                ReportColumnKind.Currency,
                0.9f,
                right: true
            ),
            Col(
                "OutstandingAmount",
                "OutstandingAmount",
                "المتبقي",
                ReportColumnKind.Currency,
                0.9f,
                right: true
            ),
            Col("IssuedAt", "IssuedAt", "تاريخ الإصدار", ReportColumnKind.Date),
            Col("DueAt", "DueAt", "تاريخ الاستحقاق", ReportColumnKind.Date),
            Col("IsOverdue", "IsOverdue", "متأخر", ReportColumnKind.Text, 0.6f),
            Col(
                "DaysOverdue",
                "DaysOverdue",
                "أيام التأخير",
                ReportColumnKind.Number,
                0.7f,
                right: true
            ),
        ];

    private static ReportTableSection BuildCurrencySummarySection(
        IReadOnlyList<AcademyFeesSummaryByCurrencyDto> summaries,
        bool hideTotals,
        bool isAr
    )
    {
        IReadOnlyList<ReportColumnSpec> cols =
        [
            Col("Currency", "Currency", "العملة", ReportColumnKind.Text, 0.8f, bold: true),
            Col(
                "TotalInvoiced",
                "Total Invoiced",
                "إجمالي المفوتر",
                ReportColumnKind.Currency,
                1.1f,
                true
            ),
            Col("TotalPaid", "Total Paid", "إجمالي المدفوع", ReportColumnKind.Currency, 1.1f, true),
            Col(
                "TotalOutstanding",
                "Total Outstanding",
                "إجمالي المتبقي",
                ReportColumnKind.Currency,
                1.1f,
                true
            ),
            Col(
                "TotalOverdue",
                "Total Overdue",
                "إجمالي المتأخرات",
                ReportColumnKind.Currency,
                1.1f,
                true
            ),
            Col(
                "OverdueCount",
                "Overdue Count",
                "عدد المتأخرات",
                ReportColumnKind.Number,
                0.9f,
                true
            ),
            Col("PaidCount", "Paid Count", "المدفوعة", ReportColumnKind.Number, 0.8f, true),
        ];

        var rows = summaries
            .Select(s =>
                (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Currency"] = s.CurrencyCode,
                        ["TotalInvoiced"] = hideTotals
                            ? "[REDACTED]"
                            : s.TotalInvoiced.ToString("F2", CultureInfo.InvariantCulture),
                        ["TotalPaid"] = hideTotals
                            ? "[REDACTED]"
                            : s.TotalPaid.ToString("F2", CultureInfo.InvariantCulture),
                        ["TotalOutstanding"] = hideTotals
                            ? "[REDACTED]"
                            : s.TotalOutstanding.ToString("F2", CultureInfo.InvariantCulture),
                        ["TotalOverdue"] = hideTotals
                            ? "[REDACTED]"
                            : s.TotalOverdue.ToString("F2", CultureInfo.InvariantCulture),
                        ["OverdueCount"] = s.OverdueCount.ToString(CultureInfo.InvariantCulture),
                        ["PaidCount"] = s.PaidCount.ToString(CultureInfo.InvariantCulture),
                    }
            )
            .ToList();

        return new ReportTableSection(
            isAr ? "ملخص المستحقات حسب العملة" : "Currency-Isolated Summary",
            cols,
            rows,
            EmptyMessage: isAr ? "لا توجد بيانات عملات" : "No currency buckets"
        );
    }

    private static IReadOnlyList<ReportKpiCard> BuildKpiCards(
        IReadOnlyList<AcademyFeesSummaryByCurrencyDto> summaries,
        int rowCount,
        bool hideTotals,
        bool isAr
    )
    {
        var primary = summaries.FirstOrDefault();
        var cur = string.IsNullOrWhiteSpace(primary?.CurrencyCode) ? null : primary.CurrencyCode;
        var curLabel = cur is not null ? $" ({cur})" : string.Empty;
        var invoicedText = cur is not null ? $"{cur} {(primary?.TotalInvoiced ?? 0m):N2}" : "—";
        var outstandingText = cur is not null
            ? $"{cur} {(primary?.TotalOutstanding ?? 0m):N2}"
            : "—";
        var overdueText = cur is not null ? $"{cur} {(primary?.TotalOverdue ?? 0m):N2}" : "—";
        var cards = new List<ReportKpiCard>
        {
            new(
                isAr ? "إجمالي السجلات" : "Total Receivables",
                rowCount.ToString("N0", CultureInfo.InvariantCulture),
                isAr
                    ? $"{summaries.Count} عملة معزولة"
                    : $"{summaries.Count} isolated currency buckets",
                NexusDocumentPalette.InfoHex,
                true
            ),
            new(
                isAr ? $"إجمالي المفوتر{curLabel}" : $"Invoiced{curLabel}",
                hideTotals ? (isAr ? "مقيد (FLS)" : "Restricted") : invoicedText,
                isAr
                    ? $"{primary?.InvoicedCount ?? 0} فاتورة"
                    : $"{primary?.InvoicedCount ?? 0} invoiced",
                NexusDocumentPalette.LightAccentTextHex,
                true,
                hideTotals
            ),
            new(
                isAr ? $"المتبقي{curLabel}" : $"Outstanding{curLabel}",
                hideTotals ? (isAr ? "مقيد (FLS)" : "Restricted") : outstandingText,
                isAr
                    ? $"{primary?.OutstandingCount ?? 0} قيد التحصيل"
                    : $"{primary?.OutstandingCount ?? 0} open",
                NexusDocumentPalette.WarningHex,
                (primary?.TotalOutstanding ?? 0m) == 0m,
                hideTotals
            ),
            new(
                isAr ? $"المتأخرات{curLabel}" : $"Overdue{curLabel}",
                hideTotals ? (isAr ? "مقيد (FLS)" : "Restricted") : overdueText,
                isAr
                    ? $"{primary?.OverdueCount ?? 0} متأخر"
                    : $"{primary?.OverdueCount ?? 0} overdue",
                NexusDocumentPalette.DestructiveHex,
                (primary?.OverdueCount ?? 0) == 0,
                hideTotals
            ),
        };
        return cards;
    }

    private List<KeyValuePair<string, string>> BuildAppliedFilters(
        Guid? branchId,
        string? billingStatus,
        bool? overdueOnly,
        string? currencyCode,
        bool isAr
    )
    {
        var list = new List<KeyValuePair<string, string>>();
        if (branchId.HasValue)
            list.Add(new(isAr ? "الفرع" : "Branch", _idEncryption.Encrypt(branchId.Value)));
        if (!string.IsNullOrWhiteSpace(billingStatus))
            list.Add(new(isAr ? "حالة الفوترة" : "Billing Status", billingStatus));
        if (overdueOnly.HasValue)
            list.Add(
                new(isAr ? "المتأخرات فقط" : "Overdue Only", overdueOnly.Value ? "Yes" : "No")
            );
        if (!string.IsNullOrWhiteSpace(currencyCode))
            list.Add(new(isAr ? "العملة" : "Currency", currencyCode.ToUpperInvariant()));
        return list;
    }

    private string ResolveScopeLabel(string? scopeEn, string? scopeAr, bool isAr)
    {
        if (isAr)
            return !string.IsNullOrWhiteSpace(scopeAr)
                ? scopeAr
                : (
                    _currentUser.IsSystemProtectedUser
                        ? "كافة فروع المستأجر"
                        : "نطاق الأكاديمية المحدد"
                );

        return !string.IsNullOrWhiteSpace(scopeEn)
            ? scopeEn
            : (
                _currentUser.IsSystemProtectedUser
                    ? "All Tenant Branches"
                    : "Scoped Academy Access"
            );
    }

    private Guid? ResolveGuidFilter(IReadOnlyDictionary<string, string>? filters, string key)
    {
        var raw = TryGetFilter(filters, key);
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var decrypted = _idEncryption.TryDecrypt(raw);
        if (decrypted.HasValue && decrypted.Value != Guid.Empty)
            return decrypted.Value;

        return Guid.TryParse(raw, out var parsed) && parsed != Guid.Empty ? parsed : null;
    }

    private static string? TryGetFilter(IReadOnlyDictionary<string, string>? filters, string key) =>
        filters is not null
        && filters.TryGetValue(key, out var val)
        && !string.IsNullOrWhiteSpace(val)
            ? val.Trim()
            : null;

    private static string Clean(string? value) =>
        string.IsNullOrEmpty(value)
            ? string.Empty
            : CsvFormulaGuard.Neutralize(CsvFormulaGuard.StripBidiControls(value));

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
