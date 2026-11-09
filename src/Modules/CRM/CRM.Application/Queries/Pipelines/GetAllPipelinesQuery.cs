using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.DTOs.Pipelines;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Pipelines;

/// <summary>
/// Query retrieving all Deal and Lead pipelines for the current tenant with relational stages, transitions, and rules.
/// </summary>
public sealed record GetAllPipelinesQuery
    : IQuery<Result<IReadOnlyList<PipelineDefinitionDto>>>,
        IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
