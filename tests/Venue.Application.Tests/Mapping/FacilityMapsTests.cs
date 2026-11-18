using AstraFlow.Assertions;
using Venue.Application.Mapping;
using Venue.Domain.Entities;
using Xunit;

namespace Venue.Application.Tests.Mapping;

/// <summary>
/// Unit tests for compile-time <see cref="FacilityMaps"/> projections on <see cref="FacilityModel"/>.
/// </summary>
public class FacilityMapsTests
{
    /// <summary>
    /// Verifies that <see cref="FacilityMaps.ToDto(FacilityModel)"/> projects scalar properties, amenities, and courts accurately.
    /// </summary>
    [Fact]
    public void ToDto_ShouldMapFacilityWithNestedCourtsAndAmenities_Accurately()
    {
        // Arrange - AstraFlow 2.4.7 collection mapping test
        var facilityId = Guid.NewGuid();
        var court1Id = Guid.NewGuid();
        var court2Id = Guid.NewGuid();

        var facility = new FacilityModel
        {
            Id = facilityId,
            Code = "FAC-A1",
            Name = "Al-Ahly Sports Complex",
            Description = "Main multi-sport stadium and courts complex",
        };
        facility.AddAmenities(["Locker Rooms", "Floodlights", "Cafeteria", "Pro Shop"]);
        facility.AddCourts(
        [
            new Court
            {
                Id = court1Id,
                Name = "Center Pitch 1",
                SurfaceType = "Hybrid Grass",
                HourlyRate = 250m,
                IsIndoor = false,
                Capacity = 22,
                IsActive = true,
            },
            new Court
            {
                Id = court2Id,
                Name = "Tennis Court 1",
                SurfaceType = "Hardcourt",
                HourlyRate = 80m,
                IsIndoor = true,
                Capacity = 4,
                IsActive = true,
            },
        ]);

        // Act - Call compile-time source-generated mapping
        var dto = facility.ToDto();

        // Assert - Verify scalar properties and nested collection projections
        dto.Should().NotBeNull();
        dto.Id.Should().Be(facilityId);
        dto.Code.Should().Be("FAC-A1");
        dto.Name.Should().Be("Al-Ahly Sports Complex");
        dto.Description.Should().Be("Main multi-sport stadium and courts complex");
        dto.Amenities.Should().HaveCount(4);
        dto.Amenities.Should().Contain(["Locker Rooms", "Floodlights", "Cafeteria", "Pro Shop"]);
        dto.Courts.Should().HaveCount(2);
        dto.Courts[0].Id.Should().Be(court1Id);
        dto.Courts[0].Name.Should().Be("Center Pitch 1");
        dto.Courts[0].SurfaceType.Should().Be("Hybrid Grass");
        dto.Courts[1].Id.Should().Be(court2Id);
        dto.Courts[1].HourlyRate.Should().Be(80m);
    }

    /// <summary>
    /// Verifies that passing a null facility model throws <see cref="ArgumentNullException"/>.
    /// </summary>
    [Fact]
    public void ToDto_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        // Arrange
        FacilityModel? nullFacility = null;

        // Act & Assert
        var act = () => nullFacility!.ToDto();
        act.Should().Throw<ArgumentNullException>();
    }

    /// <summary>
    /// Verifies that empty amenities and courts collections map to empty lists cleanly.
    /// </summary>
    [Fact]
    public void ToDto_WhenCollectionsAreEmpty_MapsEmptyLists()
    {
        // Arrange
        var facilityId = Guid.NewGuid();
        var facility = new FacilityModel
        {
            Id = facilityId,
            Code = "EMP-01",
            Name = "Empty Facility",
        };

        // Act
        var dto = facility.ToDto();

        // Assert
        dto.Should().NotBeNull();
        dto.Id.Should().Be(facilityId);
        dto.Amenities.Should().BeEmpty();
        dto.Courts.Should().BeEmpty();
    }
}
