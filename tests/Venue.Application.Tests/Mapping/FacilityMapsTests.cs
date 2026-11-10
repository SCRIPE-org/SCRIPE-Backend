using AwesomeAssertions;
using Venue.Application.DTOs;
using Venue.Application.Mapping;
using Venue.Domain.Entities;
using Xunit;

namespace Venue.Application.Tests.Mapping;

public class FacilityMapsTests
{
    [Fact]
    public void ToDto_ShouldMapFacilityWithNestedCourtsAndAmenities_Accurately()
    {
        // Arrange - AstraFlow 2.3.0 collection mapping test
        var facility = new FacilityModel
        {
            Id = "fac_al_ahly_main",
            Code = "FAC-A1",
            Name = "Al-Ahly Sports Complex",
            Description = "Main multi-sport stadium and courts complex",
            Amenities = ["Locker Rooms", "Floodlights", "Cafeteria", "Pro Shop"],
            Courts =
            [
                new Court
                {
                    Id = "court_p1",
                    Name = "Center Pitch 1",
                    SurfaceType = "Hybrid Grass",
                    HourlyRate = 250m,
                    IsIndoor = false,
                    Capacity = 22,
                    IsActive = true,
                },
                new Court
                {
                    Id = "court_t1",
                    Name = "Tennis Court 1",
                    SurfaceType = "Hardcourt",
                    HourlyRate = 80m,
                    IsIndoor = true,
                    Capacity = 4,
                    IsActive = true,
                },
            ],
        };

        // Act - Call compile-time source-generated mapping
        var dto = facility.ToDto();

        // Assert - Verify scalar properties and nested collection projections
        dto.Should().NotBeNull();
        dto.Id.Should().Be("fac_al_ahly_main");
        dto.Code.Should().Be("FAC-A1");
        dto.Name.Should().Be("Al-Ahly Sports Complex");
        dto.Description.Should().Be("Main multi-sport stadium and courts complex");
        dto.Amenities.Should().HaveCount(4);
        dto.Amenities.Should().Contain(["Locker Rooms", "Floodlights", "Cafeteria", "Pro Shop"]);
        dto.Courts.Should().HaveCount(2);
        dto.Courts[0].Id.Should().Be("court_p1");
        dto.Courts[0].Name.Should().Be("Center Pitch 1");
        dto.Courts[0].SurfaceType.Should().Be("Hybrid Grass");
        dto.Courts[1].Id.Should().Be("court_t1");
        dto.Courts[1].HourlyRate.Should().Be(80m);
    }

    [Fact]
    public void ToDto_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        // Arrange
        FacilityModel? nullFacility = null;

        // Act & Assert
        var act = () => nullFacility!.ToDto();
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ToDto_WhenCollectionsAreEmpty_MapsEmptyLists()
    {
        // Arrange
        var facility = new FacilityModel
        {
            Id = "fac_empty",
            Code = "EMP-01",
            Name = "Empty Facility",
            Amenities = [],
            Courts = [],
        };

        // Act
        var dto = facility.ToDto();

        // Assert
        dto.Should().NotBeNull();
        dto.Amenities.Should().BeEmpty();
        dto.Courts.Should().BeEmpty();
    }
}
