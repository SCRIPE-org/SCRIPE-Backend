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
/// Deprecate a theme with a notice and optional replacement.
/// </summary>
public sealed class DeprecateThemeCommandHandler : IRequestHandler<DeprecateThemeCommand, Result>
{
    private readonly ILoginThemeRepository _themeRepo;
    private readonly IIdentityUnitOfWork _unitOfWork;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeprecateThemeCommandHandler"/> class.
    /// </summary>
    public DeprecateThemeCommandHandler(
        ILoginThemeRepository themeRepo,
        IIdentityUnitOfWork unitOfWork
    )
    {
        _themeRepo = themeRepo;
        _unitOfWork = unitOfWork;
    }

    /// <summary>
    /// Handles the deprecate theme operation.
    /// </summary>
    public async Task<Result> Handle(DeprecateThemeCommand request, CancellationToken ct)
    {
        var theme = await _themeRepo.GetBySlugAsync(request.Slug, ct);
        if (theme == null)
            return Result.Failure(
                Error.NotFound("Theme.NotFound", $"Theme '{request.Slug}' not found")
            );

        // Validate replacement slug exists if provided
        if (!string.IsNullOrEmpty(request.ReplacedBySlug))
        {
            var replacement = await _themeRepo.GetBySlugAsync(request.ReplacedBySlug, ct);
            if (replacement == null || !replacement.IsActive)
                return Result.Failure(
                    Error.Validation(
                        "Theme.InvalidReplacement",
                        $"Replacement theme '{request.ReplacedBySlug}' not found"
                    )
                );
        }

        theme.DeprecatedAt = DateTime.UtcNow;
        theme.DeprecationNotice = request.DeprecationNotice;
        theme.ReplacedBySlug = request.ReplacedBySlug;

        _themeRepo.Update(theme);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
