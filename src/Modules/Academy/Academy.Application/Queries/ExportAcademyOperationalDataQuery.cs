using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Academy.Application.Queries;

public sealed record ExportAcademyOperationalDataQuery(
    string Dataset, // "athletes", "enrollments", "groups", "trials"
    Guid? BranchId = null,
    Guid? ProgramId = null,
    Guid? SeasonId = null
) : IQuery<Result<ExportCsvResultDto>>, IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed record ExportCsvResultDto(
    byte[] CsvBytes,
    string ContentType,
    string FileName,
    int RowCount
);
