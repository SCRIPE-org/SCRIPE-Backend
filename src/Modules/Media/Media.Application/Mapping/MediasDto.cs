using AstraFlow.Mapper;

namespace Media.Application.Mapping;

/// <summary>
/// Compile-time source-generated detail projection for <see cref="Domain.Entities.Medias"/>.
/// </summary>
public class MediasDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }

    [AstraValueConverter(typeof(MediasMaps), nameof(MediasMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(MediasMaps), nameof(MediasMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }
}
