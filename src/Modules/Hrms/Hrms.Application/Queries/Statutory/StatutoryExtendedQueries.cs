using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.Common;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.Statutory;

public sealed record NosiForm2RowDto(
    string EmployeeCode,
    string EmployeeName,
    string? NationalId,
    string? SocialInsuranceNumber,
    DateOnly HireDate,
    bool IsSubjectToSocialInsurance,
    decimal? ReferenceMonthlySalary,
    decimal? InsurableWage,
    decimal? AnnualEmployeeShare,
    decimal? AnnualEmployerShare,
    bool MissingComplianceId
);

public sealed record NosiForm2ReportDto(
    int Year,
    int TotalInsuredCount,
    int MissingComplianceCount,
    decimal? TotalInsurableWages,
    decimal? TotalAnnualEmployeeShare,
    decimal? TotalAnnualEmployerShare,
    string Currency,
    string FilingDisclaimer,
    bool IsRedacted,
    IReadOnlyList<NosiForm2RowDto> Rows
);

public sealed record EtaQuarterlyRowDto(
    string EmployeeCode,
    string EmployeeName,
    string? NationalId,
    string? TaxId,
    decimal? QuarterlyGrossEarnings,
    decimal? QuarterlyTaxWithheld,
    decimal? QuarterlyMartyrsFund,
    decimal? QuarterlyNetPayable,
    int RunsIncluded,
    bool MissingTaxId
);

public sealed record EtaQuarterlyReportDto(
    int Year,
    int Quarter,
    int FinalizedRunsCount,
    decimal? TotalGrossEarnings,
    decimal? TotalTaxWithheld,
    decimal? TotalMartyrsFund,
    decimal? TotalNetPayable,
    string Currency,
    string FilingDisclaimer,
    bool IsRedacted,
    IReadOnlyList<EtaQuarterlyRowDto> Rows
);

public sealed record GetNosiForm2ReportQuery(int Year)
    : IQuery<Result<NosiForm2ReportDto>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetNosiForm2ReportQueryHandler(
    IStaffMemberRepository staffRepo,
    IStaffPersonalRecordRepository personalRepo,
    ICompensationRecordRepository compRepo,
    ICurrentUser currentUser
) : IRequestHandler<GetNosiForm2ReportQuery, Result<NosiForm2ReportDto>>
{
    public const string Disclaimer =
        "Working preparation sheet aligned with NOSI Form 2 (Annual Social Insurance Roster) fields. "
        + "Not an official certified NOSI e-portal submission file; verify against the latest NOSI portal schema before filing.";

    public async Task<Result<NosiForm2ReportDto>> Handle(
        GetNosiForm2ReportQuery query,
        CancellationToken ct
    )
    {
        if (query.Year is < 2000 or > 2100)
            return Error.Validation("InvalidYear", "Year must be between 2000 and 2100.");

        var (items, _) = await staffRepo.GetScopedPagedAsync(
            page: 1,
            pageSize: 1000,
            status: "Active",
            ct: ct
        );
        var (minCap, maxCap) = query.Year >= 2026 ? (2_700m, 16_700m) : (2_300m, 14_500m);
        var asOf = new DateOnly(query.Year, 1, 1);
        var endAsOf = new DateOnly(query.Year, 12, 31);
        var staffIds = items.Select(s => s.Id).ToList();
        var rates = staffIds.Count > 0
            ? await compRepo.GetRatesForPeriodAsync(staffIds, asOf, endAsOf, ct)
            : [];
        bool canView = currentUser.HasPermission("payroll.view-sensitive") || currentUser.HasPermission("statutory-compliance.export");

        var rows = new List<NosiForm2RowDto>(items.Count);
        int insured = 0, missing = 0;
        decimal totInsurable = 0m, totEmp = 0m, totEmpr = 0m;

        foreach (var s in items.OrderBy(x => x.EmployeeCode))
        {
            var pr = await personalRepo.GetByStaffMemberIdAsync(s.Id, ct);
            var activeRate = rates
                .Where(r => r.StaffMemberId == s.Id)
                .OrderByDescending(r => r.EffectiveFrom)
                .FirstOrDefault();
            decimal refSalary = activeRate is null
                ? 0m
                : activeRate.WageBasis == WageBasis.Daily
                    ? activeRate.BaseRate * 30m
                    : activeRate.WageBasis == WageBasis.Hourly
                        ? activeRate.BaseRate * 240m
                        : activeRate.BaseRate;
            decimal insurable = s.IsSubjectToSocialInsurance && refSalary > 0m
                ? Math.Clamp(refSalary, minCap, maxCap)
                : 0m;
            decimal annEmp = Math.Round(insurable * 0.11m * 12m, 2, MidpointRounding.AwayFromZero);
            decimal annEmpr = Math.Round(insurable * 0.1875m * 12m, 2, MidpointRounding.AwayFromZero);
            bool missId = s.IsSubjectToSocialInsurance &&
                (string.IsNullOrWhiteSpace(pr?.NationalId) || string.IsNullOrWhiteSpace(pr?.SocialInsuranceNumber));

            if (s.IsSubjectToSocialInsurance) insured++;
            if (missId) missing++;
            totInsurable += insurable;
            totEmp += annEmp;
            totEmpr += annEmpr;

            rows.Add(new NosiForm2RowDto(
                s.EmployeeCode,
                s.DisplayName,
                canView ? pr?.NationalId : PersonalRecordMaskingHelper.MaskIdentifier(pr?.NationalId),
                canView ? pr?.SocialInsuranceNumber : PersonalRecordMaskingHelper.MaskIdentifier(pr?.SocialInsuranceNumber),
                DateOnly.FromDateTime(s.HireDate),
                s.IsSubjectToSocialInsurance,
                canView ? refSalary : null,
                canView ? insurable : null,
                canView ? annEmp : null,
                canView ? annEmpr : null,
                missId
            ));
        }

        return new NosiForm2ReportDto(
            query.Year,
            insured,
            missing,
            canView ? totInsurable : null,
            canView ? totEmp : null,
            canView ? totEmpr : null,
            "EGP",
            Disclaimer,
            !canView,
            rows
        );
    }
}

public sealed record GetEtaQuarterlyReportQuery(int Year, int Quarter)
    : IQuery<Result<EtaQuarterlyReportDto>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetEtaQuarterlyReportQueryHandler(
    IPayrollRunRepository runRepo,
    IStaffPersonalRecordRepository personalRepo,
    ICurrentUser currentUser
) : IRequestHandler<GetEtaQuarterlyReportQuery, Result<EtaQuarterlyReportDto>>
{
    public const string Disclaimer =
        "Working preparation sheet aligned with ETA Form 4 (Quarterly Salary Tax Return) totals. "
        + "Not an official certified ETA e-tax XML file; verify against the latest ETA portal template before submission.";

    public async Task<Result<EtaQuarterlyReportDto>> Handle(
        GetEtaQuarterlyReportQuery query,
        CancellationToken ct
    )
    {
        if (query.Year is < 2000 or > 2100 || query.Quarter is < 1 or > 4)
            return Error.Validation("InvalidPeriod", "Specify a valid year (2000-2100) and quarter (1-4).");

        var startMonth = (query.Quarter - 1) * 3 + 1;
        var endMonth = startMonth + 2;
        var allRuns = await runRepo.ListRunsAsync(null, ct);
        var finalizedRuns = allRuns
            .Where(r =>
                r.Status == PayrollRunStatus.Finalized
                && r.PayrollPeriod is not null
                && r.PayrollPeriod.StartDate.Year == query.Year
                && r.PayrollPeriod.StartDate.Month >= startMonth
                && r.PayrollPeriod.StartDate.Month <= endMonth
            )
            .ToList();

        bool canView = currentUser.HasPermission("payroll.view-sensitive") || currentUser.HasPermission("statutory-compliance.export");
        var agg = new Dictionary<Guid, (string Code, string Name, decimal Gross, decimal Tax, decimal Martyrs, decimal Net, int Count)>();

        foreach (var run in finalizedRuns)
        {
            var results = await runRepo.GetEmployeeResultsByRunIdAsync(run.Id, ct);
            foreach (var e in results)
            {
                if (!agg.TryGetValue(e.StaffMemberId, out var cur))
                    cur = (e.StaffMember?.EmployeeCode ?? "", e.StaffMember?.DisplayName ?? "", 0m, 0m, 0m, 0m, 0);
                agg[e.StaffMemberId] = (
                    cur.Code,
                    cur.Name,
                    cur.Gross + e.GrossEarnings,
                    cur.Tax + e.IncomeTaxWithholdingAmount,
                    cur.Martyrs + e.MartyrsFundAmount,
                    cur.Net + e.NetPayable,
                    cur.Count + 1
                );
            }
        }

        var rows = new List<EtaQuarterlyRowDto>(agg.Count);
        decimal totGross = 0m, totTax = 0m, totMartyrs = 0m, totNet = 0m;
        foreach (var kv in agg.OrderBy(x => x.Value.Code))
        {
            var pr = await personalRepo.GetByStaffMemberIdAsync(kv.Key, ct);
            totGross += kv.Value.Gross;
            totTax += kv.Value.Tax;
            totMartyrs += kv.Value.Martyrs;
            totNet += kv.Value.Net;
            rows.Add(new EtaQuarterlyRowDto(
                kv.Value.Code,
                kv.Value.Name,
                canView ? pr?.NationalId : PersonalRecordMaskingHelper.MaskIdentifier(pr?.NationalId),
                canView ? pr?.TaxId : PersonalRecordMaskingHelper.MaskIdentifier(pr?.TaxId),
                canView ? kv.Value.Gross : null,
                canView ? kv.Value.Tax : null,
                canView ? kv.Value.Martyrs : null,
                canView ? kv.Value.Net : null,
                kv.Value.Count,
                string.IsNullOrWhiteSpace(pr?.TaxId)
            ));
        }

        return new EtaQuarterlyReportDto(
            query.Year,
            query.Quarter,
            finalizedRuns.Count,
            canView ? totGross : null,
            canView ? totTax : null,
            canView ? totMartyrs : null,
            canView ? totNet : null,
            "EGP",
            Disclaimer,
            !canView,
            rows
        );
    }
}
