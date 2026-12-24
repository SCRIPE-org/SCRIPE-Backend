using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.Statutory;

public sealed record GetSocialInsuranceReportQuery(string PayrollRunId)
    : IQuery<Result<SocialInsuranceReportDto>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetSocialInsuranceReportQueryHandler(
    IPayrollRunRepository runRepo,
    IStaffPersonalRecordRepository personalRepo,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<GetSocialInsuranceReportQuery, Result<SocialInsuranceReportDto>>
{
    public async Task<Result<SocialInsuranceReportDto>> Handle(
        GetSocialInsuranceReportQuery query,
        CancellationToken ct
    )
    {
        var runId = enc.TryDecrypt(query.PayrollRunId);
        if (!runId.HasValue) return Error.Validation("InvalidRunId", "Invalid payroll run ID.");
        var run = await runRepo.GetByIdAsync(runId.Value, ct);
        if (run is null || run.TenantId != currentUser.TenantId)
            return Error.NotFound("RunNotFound", "Payroll run not found.");
        if (run.Status != PayrollRunStatus.Finalized)
            return Error.Conflict("RunNotFinalized", "Statutory reports require a finalized payroll run.");

        var employees = await runRepo.GetEmployeeResultsByRunIdAsync(run.Id, ct);
        bool canViewSensitive = currentUser.HasPermission("payroll.view-sensitive") || currentUser.HasPermission("personal-records.view-sensitive");

        var rows = new List<SocialInsuranceEmployeeRowDto>(employees.Count);
        decimal totalInsurable = 0m, totalEmpSi = 0m, totalEmprSi = 0m;
        int missingCount = 0;

        foreach (var e in employees.OrderBy(x => x.StaffMember?.EmployeeCode))
        {
            var pr = await personalRepo.GetByStaffMemberIdAsync(e.StaffMemberId, ct);
            var isSubject = e.StaffMember?.IsSubjectToSocialInsurance ?? true;
            var missing = isSubject && (string.IsNullOrWhiteSpace(pr?.NationalId) || string.IsNullOrWhiteSpace(pr?.SocialInsuranceNumber));
            if (missing) missingCount++;

            var empSi = e.EmployeeSocialInsuranceAmount;
            var emprSi = e.EmployerSocialInsuranceAmount != 0m ? e.EmployerSocialInsuranceAmount : e.EmployerStatutoryContributions;
            var totSi = empSi + emprSi;

            totalInsurable += e.InsurableWage;
            totalEmpSi += empSi;
            totalEmprSi += emprSi;

            rows.Add(new SocialInsuranceEmployeeRowDto(
                enc.Encrypt(e.StaffMemberId),
                e.StaffMember?.EmployeeCode ?? string.Empty,
                e.StaffMember?.DisplayName ?? string.Empty,
                canViewSensitive ? pr?.NationalId : PersonalRecordMaskingHelper.MaskIdentifier(pr?.NationalId),
                canViewSensitive ? pr?.SocialInsuranceNumber : PersonalRecordMaskingHelper.MaskIdentifier(pr?.SocialInsuranceNumber),
                null,
                null,
                isSubject,
                canViewSensitive ? e.InsurableWage : null,
                canViewSensitive ? empSi : null,
                canViewSensitive ? emprSi : null,
                canViewSensitive ? totSi : null,
                missing
            ));
        }

        var expectedEmpr = employees.Sum(e => e.EmployerStatutoryContributions);
        var variance = expectedEmpr - totalEmprSi;

        return new SocialInsuranceReportDto(
            enc.Encrypt(run.Id),
            run.RunNumber,
            run.PayrollPeriod?.Name ?? string.Empty,
            run.PayrollPeriod?.Year ?? run.RunDate.Year,
            run.PayrollPeriod?.Month ?? run.RunDate.Month,
            rows.Count,
            missingCount,
            canViewSensitive ? totalInsurable : null,
            canViewSensitive ? totalEmpSi : null,
            canViewSensitive ? totalEmprSi : null,
            canViewSensitive ? totalEmpSi + totalEmprSi : null,
            variance,
            "EGP",
            !canViewSensitive,
            rows
        );
    }
}

public sealed record GetIncomeTaxReportQuery(string PayrollRunId)
    : IQuery<Result<IncomeTaxReportDto>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetIncomeTaxReportQueryHandler(
    IPayrollRunRepository runRepo,
    IStaffPersonalRecordRepository personalRepo,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<GetIncomeTaxReportQuery, Result<IncomeTaxReportDto>>
{
    public async Task<Result<IncomeTaxReportDto>> Handle(
        GetIncomeTaxReportQuery query,
        CancellationToken ct
    )
    {
        var runId = enc.TryDecrypt(query.PayrollRunId);
        if (!runId.HasValue) return Error.Validation("InvalidRunId", "Invalid payroll run ID.");
        var run = await runRepo.GetByIdAsync(runId.Value, ct);
        if (run is null || run.TenantId != currentUser.TenantId)
            return Error.NotFound("RunNotFound", "Payroll run not found.");
        if (run.Status != PayrollRunStatus.Finalized)
            return Error.Conflict("RunNotFinalized", "Statutory reports require a finalized payroll run.");

        var employees = await runRepo.GetEmployeeResultsByRunIdAsync(run.Id, ct);
        bool canViewSensitive = currentUser.HasPermission("payroll.view-sensitive") || currentUser.HasPermission("personal-records.view-sensitive");

        var rows = new List<IncomeTaxEmployeeRowDto>(employees.Count);
        decimal totalGross = 0m, totalTax = 0m, totalMartyrs = 0m, totalNet = 0m;
        int missingTaxCount = 0;

        foreach (var e in employees.OrderBy(x => x.StaffMember?.EmployeeCode))
        {
            var pr = await personalRepo.GetByStaffMemberIdAsync(e.StaffMemberId, ct);
            var missing = string.IsNullOrWhiteSpace(pr?.TaxId) && string.IsNullOrWhiteSpace(pr?.NationalId);
            if (missing) missingTaxCount++;

            totalGross += e.GrossEarnings;
            totalTax += e.IncomeTaxWithholdingAmount;
            totalMartyrs += e.MartyrsFundAmount;
            totalNet += e.NetPayable;

            rows.Add(new IncomeTaxEmployeeRowDto(
                enc.Encrypt(e.StaffMemberId),
                e.StaffMember?.EmployeeCode ?? string.Empty,
                e.StaffMember?.DisplayName ?? string.Empty,
                canViewSensitive ? pr?.NationalId : PersonalRecordMaskingHelper.MaskIdentifier(pr?.NationalId),
                canViewSensitive ? pr?.TaxId : PersonalRecordMaskingHelper.MaskIdentifier(pr?.TaxId),
                null,
                null,
                canViewSensitive ? e.GrossEarnings : null,
                canViewSensitive ? e.AnnualTaxableIncome : null,
                canViewSensitive ? e.IncomeTaxWithholdingAmount : null,
                canViewSensitive ? e.MartyrsFundAmount : null,
                canViewSensitive ? e.NetPayable : null,
                missing
            ));
        }

        var variance = run.TotalNetPayable - totalNet;
        return new IncomeTaxReportDto(
            enc.Encrypt(run.Id),
            run.RunNumber,
            run.PayrollPeriod?.Name ?? string.Empty,
            run.PayrollPeriod?.Year ?? run.RunDate.Year,
            run.PayrollPeriod?.Month ?? run.RunDate.Month,
            rows.Count,
            missingTaxCount,
            canViewSensitive ? totalGross : null,
            canViewSensitive ? totalTax : null,
            canViewSensitive ? totalMartyrs : null,
            canViewSensitive ? totalNet : null,
            variance,
            "EGP",
            !canViewSensitive,
            rows
        );
    }
}
