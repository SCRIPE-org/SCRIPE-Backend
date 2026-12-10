using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.DTOs.Pipelines;

namespace CRM.Application.Queries.Pipelines;

/// <summary>
/// Handler for <see cref="GetPipelineTemplatesQuery"/> returning canonical Deal and Lead workflow templates.
/// </summary>
public sealed class GetPipelineTemplatesQueryHandler
    : IRequestHandler<GetPipelineTemplatesQuery, Result<IReadOnlyList<PipelineDefinitionDto>>>
{
    private readonly ICrmPipelineTemplateProvider _templateProvider;
    private readonly ICurrentUser _currentUser;

    public GetPipelineTemplatesQueryHandler(
        ICrmPipelineTemplateProvider templateProvider,
        ICurrentUser currentUser
    )
    {
        _templateProvider = templateProvider;
        _currentUser = currentUser;
    }

    public Task<Result<IReadOnlyList<PipelineDefinitionDto>>> Handle(
        GetPipelineTemplatesQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Task.FromResult<Result<IReadOnlyList<PipelineDefinitionDto>>>(
                Error.Forbidden(
                    "CRM_TENANT_CONTEXT_REQUIRED",
                    "A valid tenant context is required."
                )
            );
        }

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("crm.pipelines.read")
        )
        {
            return Task.FromResult<Result<IReadOnlyList<PipelineDefinitionDto>>>(
                Error.Forbidden("CRM_FORBIDDEN", "Missing required permission: crm.pipelines.read.")
            );
        }

        return Task.FromResult(
            Result<IReadOnlyList<PipelineDefinitionDto>>.Success(_templateProvider.GetTemplates())
        );
    }
}
