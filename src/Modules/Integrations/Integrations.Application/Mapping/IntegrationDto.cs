using AstraFlow.Mapper;

namespace Integrations.Application.Mapping;

/// <summary>
/// Compile-time source-generated detail projection for <see cref="Domain.Entities.Integration"/>.
/// </summary>
public class IntegrationDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }

    [AstraValueConverter(typeof(IntegrationMaps), nameof(IntegrationMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(IntegrationMaps), nameof(IntegrationMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }
}
