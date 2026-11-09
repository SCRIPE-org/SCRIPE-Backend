using AstraFlow.Mediator;
using Core.Application.Common;

namespace Academy.Application.Queries;

public sealed record ExportAcademyOperationalDataQuery(
    string Dataset, // "athletes", "enrollments", "groups", "trials"
    Guid? BranchId = null,
    Guid? ProgramId = null,
    Guid? SeasonId = null
) : IRequest<Result<ExportCsvResultDto>>;

public sealed record ExportCsvResultDto(
    byte[] CsvBytes,
    string ContentType,
    string FileName,
    int RowCount);
