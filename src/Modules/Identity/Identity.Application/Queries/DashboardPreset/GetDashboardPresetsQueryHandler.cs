using System.Text.RegularExpressions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.DashboardPreset;

/// <summary>
/// Executes read operations to resolve the <see cref="GetDashboardPresetsQuery"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetDashboardPresetsQueryHandler
    : IRequestHandler<GetDashboardPresetsQuery, Result<List<DashboardPresetListResponse>>>
{
    private readonly ICustomizationRepository _customizationRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of <see cref="GetDashboardPresetsQueryHandler"/>.
    /// </summary>
    /// <param name="customizationRepo">Repository for querying tenant and system customization settings.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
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

    /// <summary>
    /// Handles <see cref="GetDashboardPresetsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<List<DashboardPresetListResponse>>> Handle(
        GetDashboardPresetsQuery request,
        CancellationToken ct
    )
    {
        var presets = await _customizationRepo.GetDashboardPresetsAsync(
            _currentUser.EffectiveTenantId ?? _currentUser.TenantId,
            ct
        );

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
