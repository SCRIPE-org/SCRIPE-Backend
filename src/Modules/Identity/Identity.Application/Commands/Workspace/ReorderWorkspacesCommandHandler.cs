using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Workspace;

/// <summary>
/// Executes the business operations for processing the <see cref="ReorderWorkspacesCommand"/>.
/// Integrates with atomic database tracking changes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ReorderWorkspacesCommandHandler
    : IRequestHandler<ReorderWorkspacesCommand, Result>
{
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;

    /// <summary>
    /// Initializes a new instance of <see cref="ReorderWorkspacesCommandHandler"/>.
    /// </summary>
    public ReorderWorkspacesCommandHandler(
        IWorkspaceRepository workspaceRepository,
        IIdentityUnitOfWork unitOfWork
    )
    {
        _workspaceRepository = workspaceRepository;
        _unitOfWork = unitOfWork;
    }

    /// <summary>
    /// Updates display sort order across multiple navigation workspaces.
    /// </summary>
    public async Task<Result> Handle(ReorderWorkspacesCommand request, CancellationToken ct)
    {
        var workspaces = await _workspaceRepository.GetAllAsync(ct);
        var workspaceMap = workspaces.ToDictionary(w => w.Id);

        foreach (var (id, sortOrder) in request.Items)
        {
            if (!workspaceMap.TryGetValue(id, out var workspace))
                continue;

            workspace.SortOrder = sortOrder;
            workspace.ModifiedAt = DateTime.UtcNow;
            _workspaceRepository.Update(workspace);
            workspace.AdvanceRowVersion();
        }

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "One or more workspaces were modified by another operation. Please refresh and retry."
            );
        }

        return Result.Success();
    }
}
