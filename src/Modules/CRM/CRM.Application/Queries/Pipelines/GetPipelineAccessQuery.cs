using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.DTOs.Pipelines;
using CRM.Domain.Enums;

namespace CRM.Application.Queries.Pipelines;

/// <summary>
/// Lists active ACL entries for a CRM pipeline (authorized for <c>crm.pipelines.manage</c>
/// or local <see cref="CrmPipelineAccessLevel.Manager"/>).
/// </summary>
public sealed record GetPipelineAccessQuery(string PipelineIdOrCode)
    : IQuery<Result<IReadOnlyList<CrmPipelineAccessDto>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
