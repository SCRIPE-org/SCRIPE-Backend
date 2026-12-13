using AstraFlow.Mediator;
using Compliance.Application.DTOs;
using Core.Application.Common;

namespace Compliance.Application.Queries.Dsr;

/// <summary>
/// Query criteria record used to fetch records for get dsr by id query.
/// TenantId is null only for superadmin callers (see GetDsrListQuery's identical convention) --
/// DataSubjectRequest is not ITenantAwareEntity, so it carries no automatic tenant query
/// filter; every by-id read MUST pass and check this explicitly or it is a cross-tenant leak.
/// </summary>
public sealed record GetDsrByIdQuery(Guid DsrId, Guid? TenantId)
    : IQuery<Result<DsrDetailResponse>>,
        IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Compliance.Enabled";
}
