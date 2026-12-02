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
/// Represents DeletePipelineCommandHandler in the CRM module.
/// </summary>
public sealed class DeletePipelineCommandHandler
    : IRequestHandler<DeletePipelineCommand, Result<bool>>
{
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public DeletePipelineCommandHandler(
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

    public async Task<Result<bool>> Handle(DeletePipelineCommand request, CancellationToken ct)
    {
        var tenantCheck = PipelineCommandResolutionHelper.EnsureManageAccess(_currentUser);
        if (tenantCheck.IsFailure)
            return tenantCheck.Error;

        var tenantId = _currentUser.EffectiveTenantId!.Value;
        var target = await PipelineCommandResolutionHelper.ResolvePipelineAsync(
            _pipelineRepository,
            _idEncryption,
            request.PipelineIdOrCode,
            ct
        );
        if (target is null || target.IsDeleted || target.TenantId != tenantId)
        {
            return Error.NotFound(
                "CRM_PIPELINE_NOT_FOUND",
                $"Pipeline '{request.PipelineIdOrCode}' was not found."
            );
        }

        if (target.IsDefault)
        {
            return Error.Validation(
                "CRM_CANNOT_DELETE_ACTIVE_PIPELINE",
                "Cannot delete an active default pipeline. Activate another pipeline first."
            );
        }

        target.IsDeleted = true;
        target.DeletedAt = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(ct);
        return Result<bool>.Success(true);
    }
}
