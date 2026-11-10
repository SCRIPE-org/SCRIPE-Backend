using AstraFlow.Mapper;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Source-generated compile-time mapper for Venue Facility models using AstraFlow 2.3.0 Roslyn generator.
/// Leverages compile-time collection mapping projections (<see cref="FacilityModel.Courts"/> to <see cref="FacilityDto.Courts"/>)
/// and scalar list projections (<see cref="FacilityModel.Amenities"/> to <see cref="FacilityDto.Amenities"/>).
/// </summary>
public static partial class FacilityMaps
{
    /// <summary>
    /// Maps a <see cref="FacilityModel"/> domain entity to a <see cref="FacilityDto"/>.
    /// Supports extension method invocation: <c>facility.ToDto()</c> or method group <c>FacilityMaps.ToDto</c>.
    /// </summary>
    [AstraGenerateMapping]
    public static partial FacilityDto ToDto(this FacilityModel facility);
}
