using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Theme;

/// <summary>
/// Soft-delete a theme. System themes cannot be deleted.
/// </summary>
public sealed class DeleteThemeCommandHandler : IRequestHandler<DeleteThemeCommand, Result>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteThemeCommandHandler"/> class.
    /// </summary>
    public DeleteThemeCommandHandler(
        ILoginThemeRepository themeRepo,
        IIdentityUnitOfWork unitOfWork
    )
    {
        _themeRepo = themeRepo;
        _unitOfWork = unitOfWork;
    }

    /// <summary>
    /// Handles the delete theme operation.
    /// </summary>
    public async Task<Result> Handle(DeleteThemeCommand request, CancellationToken ct)
    {
        var theme = await _themeRepo.GetBySlugAsync(request.Slug, ct);
        if (theme == null)
            return Result.Failure(
                Error.NotFound("Theme.NotFound", $"Theme '{request.Slug}' not found")
            );

        // Business rule: system themes cannot be deleted
        if (theme.IsSystem)
            return Result.Failure(
                Error.Forbidden("Theme.SystemProtected", "System themes cannot be deleted")
            );

        theme.IsActive = false;
        _themeRepo.Update(theme);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
