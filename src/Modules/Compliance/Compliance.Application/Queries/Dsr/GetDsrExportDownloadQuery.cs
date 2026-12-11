using AstraFlow.Mediator;
using Compliance.Application.DTOs;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Compliance.Application.Queries.Dsr;

/// <summary>
/// Query criteria record used to fetch the downloadable export payload for a DSR.
/// TenantId is null only for superadmin callers -- DataSubjectRequest is not
/// ITenantAwareEntity, so this must be checked explicitly (see GetDsrByIdQuery).
/// </summary>
public sealed record GetDsrExportDownloadQuery(Guid DsrId, Guid? TenantId)
    : IQuery<Result<ReportFileDownload>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Compliance.Enabled";
}
