using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Theme;

/// <summary>
/// Bulk reorder themes in the marketplace gallery.
/// </summary>
public sealed class ReorderThemesCommandHandler : IRequestHandler<ReorderThemesCommand, Result>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;

    /// <summary>
    /// Initializes a new instance of <see cref="ReorderThemesCommandHandler"/>.
    /// </summary>
    public ReorderThemesCommandHandler(
        ILoginThemeRepository themeRepo,
        IIdentityUnitOfWork unitOfWork
    )
    {
        _themeRepo = themeRepo;
        _unitOfWork = unitOfWork;
    }

    /// <summary>
    /// Updates display ordering across marketplace themes.
    /// </summary>
    public async Task<Result> Handle(ReorderThemesCommand request, CancellationToken ct)
    {
        foreach (var (slug, order) in request.SlugToDisplayOrder)
        {
            var theme = await _themeRepo.GetBySlugAsync(slug, ct);
            if (theme != null)
            {
                theme.DisplayOrder = order;
                _themeRepo.Update(theme);
                theme.AdvanceRowVersion();
            }
        }

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "One or more themes were modified by another operation. Please refresh and retry."
            );
        }
        return Result.Success();
    }
}
