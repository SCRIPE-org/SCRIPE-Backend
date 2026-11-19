using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Workspace;

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateWorkspaceCommand"/>.
/// Integrates with atomic database tracking changes and localized response codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class UpdateWorkspaceCommandHandler : IRequestHandler<UpdateWorkspaceCommand, Result>
{
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateWorkspaceCommandHandler"/>.
    /// </summary>
    public UpdateWorkspaceCommandHandler(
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
    /// Updates bilingual display metadata, theme tokens, and activation state for a workspace.
    /// </summary>
    public async Task<Result> Handle(UpdateWorkspaceCommand request, CancellationToken ct)
    {
        var workspace = await _workspaceRepository.GetByIdAsync(request.Id, ct);
        if (workspace is null || workspace.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["workspace.notFound"]);

        if (
            request.RowVersion is { Length: > 0 }
            && workspace.RowVersion is { Length: > 0 }
            && !workspace.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The workspace record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        workspace.NameEn = request.NameEn;
        workspace.NameAr = request.NameAr;
        workspace.Icon = request.Icon;
        workspace.SortOrder = request.SortOrder;
        workspace.IsEnabled = request.IsEnabled;
        workspace.ColorHue = request.ColorHue;
        workspace.ColorChroma = request.ColorChroma;
        workspace.ModifiedAt = DateTime.UtcNow;

        _workspaceRepository.Update(workspace);
        workspace.AdvanceRowVersion();
        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The workspace record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        return Result.Success();
    }
}
