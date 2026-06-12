using Core.Application.Abstractions;

namespace Core.Infrastructure.Features;

/// <summary>
/// No-op public edition provider — returns empty lists.
/// Used when the Entitlements module is not deployed.
/// Entitlements module will register its own implementation to override this.
/// </summary>
public class NoOpPublicEditionProvider : IPublicEditionProvider
{
    /// <inheritdoc />
    public Task<IReadOnlyList<PublicEditionDto>> GetPublicEditionsAsync(
        string? categoryKey = null,
        string currency = "USD",
        string lang = "en",
        CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<PublicEditionDto>>(Array.Empty<PublicEditionDto>());

    /// <inheritdoc />
    public Task<IReadOnlyList<PublicCategoryDto>> GetPublicCategoriesAsync(
        string currency = "USD",
        string lang = "en",
        CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<PublicCategoryDto>>(Array.Empty<PublicCategoryDto>());
}
