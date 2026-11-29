using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Common;
using CRM.Application.DTOs.Pipelines;
using CRM.Application.Queries.Pipelines;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Pipelines;

/// <summary>
/// Represents ActivatePipelineCommandHandler in the CRM module.
/// </summary>
public sealed class ActivatePipelineCommandHandler
    : IRequestHandler<ActivatePipelineCommand, Result<PipelineDefinitionDto>>
{
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public ActivatePipelineCommandHandler(
        ICrmPipelineRepository pipelineRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _pipelineRepository = pipelineRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PipelineDefinitionDto>> Handle(
        ActivatePipelineCommand request,
        CancellationToken ct
    )
    {
        var tenantCheck = PipelineCommandResolutionHelper.EnsureManageAccess(_currentUser);
        if (tenantCheck.IsFailure)
            return tenantCheck.Error;

        var tenantId = _currentUser.EffectiveTenantId!.Value;
        var allPipelines = (await _pipelineRepository.GetAllPipelinesAsync(ct))
            .Where(p => p.TenantId == tenantId && !p.IsDeleted)
            .ToList();
        var target = await PipelineCommandResolutionHelper.ResolvePipelineFromListAsync(
            _idEncryption,
            allPipelines,
            request.PipelineIdOrCode
        );
        if (target is null || target.TenantId != tenantId)
        {
            return Error.NotFound(
                "CRM_PIPELINE_NOT_FOUND",
                $"Pipeline '{request.PipelineIdOrCode}' was not found."
            );
        }

        foreach (
            var p in allPipelines.Where(p =>
                string.Equals(p.EntityType, target.EntityType, StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            p.IsDefault = p.Id == target.Id;
            p.AdvanceRowVersion();
            _pipelineRepository.Update(p);
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result<PipelineDefinitionDto>.Success(
            GetAllPipelinesQueryHandler.MapPipeline(target, _idEncryption)
        );
    }
}
