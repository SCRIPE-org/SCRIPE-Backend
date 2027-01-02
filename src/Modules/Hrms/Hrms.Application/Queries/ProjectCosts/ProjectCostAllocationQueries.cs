using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using Hrms.Application.Commands.ProjectCosts;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries.ProjectCosts;

public sealed record GetProjectLabourCostBatchesQuery()
    : IQuery<Result<IReadOnlyList<ProjectLabourCostBatchDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetProjectLabourCostBatchesQueryHandler(
    IProjectLabourCostRepository repo,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<GetProjectLabourCostBatchesQuery, Result<IReadOnlyList<ProjectLabourCostBatchDto>>>
{
    public async Task<Result<IReadOnlyList<ProjectLabourCostBatchDto>>> Handle(
        GetProjectLabourCostBatchesQuery query,
        CancellationToken ct
    )
    {
        var batches = await repo.ListBatchesAsync(ct);
        bool canView = currentUser.HasPermission("payroll.view-sensitive") || currentUser.HasPermission("compensation.view");
        return batches.Select(b => ProjectCostDtoMapper.ToDto(b, enc, canView)).ToList();
    }
}

public sealed record GetProjectLabourCostBatchByIdQuery(string Id)
    : IQuery<Result<ProjectLabourCostBatchDetailDto>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetProjectLabourCostBatchByIdQueryHandler(
    IProjectLabourCostRepository repo,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<GetProjectLabourCostBatchByIdQuery, Result<ProjectLabourCostBatchDetailDto>>
{
    public async Task<Result<ProjectLabourCostBatchDetailDto>> Handle(
        GetProjectLabourCostBatchByIdQuery query,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(query.Id);
        if (!id.HasValue) return Error.Validation("InvalidBatchId", "Invalid allocation batch ID.");
        var b = await repo.GetBatchByIdAsync(id.Value, ct);
        if (b is null || b.TenantId != currentUser.TenantId)
            return Error.NotFound("BatchNotFound", "Allocation batch not found.");
        bool canView = currentUser.HasPermission("payroll.view-sensitive") || currentUser.HasPermission("compensation.view");
        return ProjectCostDtoMapper.ToDetail(b, enc, canView);
    }
}

public sealed record ExportProjectLabourCostCsvQuery(string Id)
    : IQuery<Result<(byte[] Bytes, string FileName)>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class ExportProjectLabourCostCsvQueryHandler(
    IProjectLabourCostRepository repo,
    IIdEncryptionService enc,
    ICurrentUser currentUser
) : IRequestHandler<ExportProjectLabourCostCsvQuery, Result<(byte[] Bytes, string FileName)>>
{
    public async Task<Result<(byte[] Bytes, string FileName)>> Handle(
        ExportProjectLabourCostCsvQuery query,
        CancellationToken ct
    )
    {
        var id = enc.TryDecrypt(query.Id);
        if (!id.HasValue) return Error.Validation("InvalidBatchId", "Invalid allocation batch ID.");
        var b = await repo.GetBatchByIdAsync(id.Value, ct);
        if (b is null || b.TenantId != currentUser.TenantId)
            return Error.NotFound("BatchNotFound", "Allocation batch not found.");

        var sb = new StringBuilder();
        sb.AppendLine("EmployeeCode,EmployeeName,ProjectCode,ProjectName,SiteName,Basis,Ratio,Units,GrossWage,EmployerSI,TotalCost");
        foreach (var l in b.Lines.Where(x => !x.IsDeleted).OrderBy(x => x.Project?.Code ?? "UNALLOCATED"))
        {
            sb.Append(Escape(l.StaffMember?.EmployeeCode)).Append(',')
                .Append(Escape(l.StaffMember?.DisplayName)).Append(',')
                .Append(Escape(l.Project?.Code ?? "UNALLOCATED")).Append(',')
                .Append(Escape(l.Project?.Name ?? "Unallocated Overhead")).Append(',')
                .Append(Escape(l.ConstructionSite?.Name ?? "")).Append(',')
                .Append(l.AllocationBasis).Append(',')
                .Append(l.AllocationRatio.ToString("0.######")).Append(',')
                .Append(l.WorkDaysOrUnits.ToString("0.##")).Append(',')
                .Append(l.GrossWageAmount.ToString("0.00")).Append(',')
                .Append(l.EmployerSocialInsuranceAmount.ToString("0.00")).Append(',')
                .AppendLine(l.TotalAllocatedAmount.ToString("0.00"));
        }

        var bom = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(sb.ToString());
        var bytes = bom.Concat(body).ToArray();
        var runNum = b.PayrollRun?.RunNumber ?? b.Id.ToString("N")[..8];
        return (bytes, $"project-labour-costs-{runNum}.csv");
    }

    private static string Escape(string? val)
    {
        var safe = CsvFormulaGuard.Neutralize(val ?? string.Empty);
        if (safe.Contains(',') || safe.Contains('"') || safe.Contains('\n'))
            return $"\"{safe.Replace("\"", "\"\"")}\"";
        return safe;
    }
}
