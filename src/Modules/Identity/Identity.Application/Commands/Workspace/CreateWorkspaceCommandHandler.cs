using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Workspace;

/// <summary>
/// Executes the business operations for processing the <see cref="CreateWorkspaceCommand"/>.
/// Integrates with atomic database tracking changes and localized response codes to validate rules, create records, and persist changes.
/// </summary>
public sealed class CreateWorkspaceCommandHandler
    : IRequestHandler<CreateWorkspaceCommand, Result<Guid>>
{
    private readonly IWorkspaceRepository _workspaceRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="CreateWorkspaceCommandHandler"/>.
    /// </summary>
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

    /// <summary>
    /// Creates a new custom navigation workspace after validating key uniqueness.
    /// </summary>
    public async Task<Result<Guid>> Handle(CreateWorkspaceCommand request, CancellationToken ct)
    {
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
            IsSystem = false,
            IsEnabled = true,
            CreatedAt = DateTime.UtcNow,
        };

        await _workspaceRepository.AddAsync(workspace, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return workspace.Id;
    }
}
