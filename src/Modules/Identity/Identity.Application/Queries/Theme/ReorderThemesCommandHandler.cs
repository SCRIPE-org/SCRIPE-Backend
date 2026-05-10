using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Theme;


/// <summary>
/// Bulk reorder themes in the marketplace gallery.
/// </summary>
public sealed class ReorderThemesCommandHandler
    : ICommandHandler<ReorderThemesCommand>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;

    public ReorderThemesCommandHandler(
        ILoginThemeRepository themeRepo,
        IIdentityUnitOfWork unitOfWork)
    {
        _themeRepo = themeRepo;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(ReorderThemesCommand request, CancellationToken ct)
    {
        foreach (var (slug, order) in request.SlugToDisplayOrder)
        {
            var theme = await _themeRepo.GetBySlugAsync(slug, ct);
            if (theme != null)
            {
                theme.DisplayOrder = order;
                _themeRepo.Update(theme);
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
