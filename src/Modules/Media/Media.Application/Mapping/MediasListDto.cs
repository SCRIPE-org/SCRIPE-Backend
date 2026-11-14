using AstraFlow.Mapper;

namespace Media.Application.Mapping;

/// <summary>
/// Compile-time source-generated list projection for <see cref="Domain.Entities.Medias"/>.
/// </summary>
public class MediasListDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }

    [AstraValueConverter(typeof(MediasMaps), nameof(MediasMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }
}
