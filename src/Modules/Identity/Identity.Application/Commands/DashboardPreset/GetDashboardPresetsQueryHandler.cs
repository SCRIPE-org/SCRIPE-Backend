using System.Text.RegularExpressions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.DashboardPreset;

/// <summary>
/// Executes read operations to resolve the <see cref="GetDashboardPresets"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetDashboardPresetsQueryHandler
    : IRequestHandler<GetDashboardPresetsQuery, Result<List<DashboardPresetListResponse>>>
{
    private readonly ICustomizationRepository _customizationRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    public GetDashboardPresetsQueryHandler(
        ICustomizationRepository customizationRepo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser
    )
    {
        _customizationRepo = customizationRepo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
    }

    public async Task<Result<List<DashboardPresetListResponse>>> Handle(
        GetDashboardPresetsQuery request,
        CancellationToken ct
    )
    {
        var presets = await _customizationRepo.GetDashboardPresetsAsync(_currentUser.TenantId, ct);

        var result = presets
            .Select(p => new DashboardPresetListResponse
            {
                Id = _idEncryption.Encrypt(p.Id),
                Name = p.Name,
                Slug = p.Slug,
                Description = p.Description,
                Category = p.Category,
                AccentColor = p.AccentColor,
                PreviewImageUrl = p.PreviewImageUrl,
                IsSystem = p.IsSystem,
                DisplayOrder = p.DisplayOrder,
                TagsJson = p.TagsJson,
                CreatedAt = p.CreatedAt,
            })
            .ToList();

        return result;
    }
}
