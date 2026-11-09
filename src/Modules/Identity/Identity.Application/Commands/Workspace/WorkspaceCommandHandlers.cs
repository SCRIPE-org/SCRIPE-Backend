using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Workspace;

// ── Create ──────────────────────────────────────────────────────────────────

/// <summary>
/// Executes the business operations for processing the <see cref="CreateWorkspace"/> command.
/// Integrates with atomic database tracking changes, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class CreateWorkspaceCommandHandler
    : IRequestHandler<CreateWorkspaceCommand, Result<Guid>>
{
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public CreateWorkspaceCommandHandler(
        IWorkspaceRepository workspaceRepository,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _workspaceRepository = workspaceRepository;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result<Guid>> Handle(CreateWorkspaceCommand request, CancellationToken ct)
    {
        // Key must be unique
        var existing = await _workspaceRepository.GetByKeyAsync(request.Key, ct);
        if (existing != null)
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["workspace.keyAlreadyExists", new { key = request.Key }]
            );

        var workspace = new Identity.Domain.Entities.Workspace
        {
            Id = Guid.NewGuid(),
            Key = request.Key.ToLowerInvariant(),
            NameEn = request.NameEn,
            NameAr = request.NameAr,
            Icon = request.Icon,
            SortOrder = request.SortOrder,
            ColorHue = request.ColorHue,
            ColorChroma = request.ColorChroma,
            IsSystem = false, // SuperAdmin-created workspaces are NOT system workspaces
            IsEnabled = true,
            CreatedAt = DateTime.UtcNow,
        };

        await _workspaceRepository.AddAsync(workspace, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return workspace.Id;
    }
}

// ── Update ──────────────────────────────────────────────────────────────────

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateWorkspace"/> command.
/// Integrates with atomic database tracking changes, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class UpdateWorkspaceCommandHandler : IRequestHandler<UpdateWorkspaceCommand, Result>
{
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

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

    public async Task<Result> Handle(UpdateWorkspaceCommand request, CancellationToken ct)
    {
        var workspace = await _workspaceRepository.GetByIdAsync(request.Id, ct);
        if (workspace is null || workspace.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l["workspace.notFound"]);

        workspace.NameEn = request.NameEn;
        workspace.NameAr = request.NameAr;
        workspace.Icon = request.Icon;
        workspace.SortOrder = request.SortOrder;
        workspace.IsEnabled = request.IsEnabled;
        workspace.ColorHue = request.ColorHue;
        workspace.ColorChroma = request.ColorChroma;
        workspace.ModifiedAt = DateTime.UtcNow;

        _workspaceRepository.Update(workspace);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

// ── Delete ──────────────────────────────────────────────────────────────────

/// <summary>
/// Executes the business operations for processing the <see cref="DeleteWorkspace"/> command.
/// Integrates with atomic database tracking changes, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class DeleteWorkspaceCommandHandler : IRequestHandler<DeleteWorkspaceCommand, Result>
{
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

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

// ── Reorder ──────────────────────────────────────────────────────────────────

/// <summary>
/// Executes the business operations for processing the <see cref="ReorderWorkspaces"/> command.
/// Integrates with atomic database tracking changes, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ReorderWorkspacesCommandHandler
    : IRequestHandler<ReorderWorkspacesCommand, Result>
{
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;

    public ReorderWorkspacesCommandHandler(
        IWorkspaceRepository workspaceRepository,
        IIdentityUnitOfWork unitOfWork
    )
    {
        _workspaceRepository = workspaceRepository;
        _unitOfWork = unitOfWork;
    }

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
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
