using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Workspace;

/// <summary>
/// Executes the business operations for processing the <see cref="DeleteWorkspaceCommand"/>.
/// Integrates with atomic database tracking changes and localized response codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class DeleteWorkspaceCommandHandler : IRequestHandler<DeleteWorkspaceCommand, Result>
{
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="DeleteWorkspaceCommandHandler"/>.
    /// </summary>
    public DeleteWorkspaceCommandHandler(
        IWorkspaceRepository workspaceRepository,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _workspaceRepository = workspaceRepository;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    /// <summary>
    /// Soft-deletes a non-system navigation workspace.
    /// </summary>
    public async Task<Result> Handle(DeleteWorkspaceCommand request, CancellationToken ct)
    {
        var workspace = await _workspaceRepository.GetByIdAsync(request.Id, ct);
        if (workspace is null || workspace.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["workspace.notFound"]);

        if (workspace.IsSystem)
            return Error.Forbidden(ErrorCodes.Forbidden, _l["workspace.cannotDeleteSystem"]);

        workspace.IsDeleted = true;
        workspace.DeletedAt = DateTime.UtcNow;
        workspace.ModifiedAt = DateTime.UtcNow;

        _workspaceRepository.Update(workspace);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
