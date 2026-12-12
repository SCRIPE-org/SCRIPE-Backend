using AstraFlow.Mediator;
using Compliance.Application.DTOs;
using Compliance.Domain.Enums;
using Core.Application.Common;

namespace Compliance.Application.Queries.Consent;

/// <summary>
/// Query criteria record used to fetch records for get current subject consent query.
/// Contains fields such as SubjectId.
/// </summary>
public sealed record GetCurrentSubjectConsentQuery(
    Guid SubjectId,
    SubjectType SubjectType,
    Guid TenantId
) : IQuery<Result<List<ConsentStatusResponse>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Compliance.Enabled";
}
