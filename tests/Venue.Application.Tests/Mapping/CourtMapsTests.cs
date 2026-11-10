using AwesomeAssertions;
using Venue.Application.Mapping;
using Venue.Domain.Entities;
using Xunit;

namespace Venue.Application.Tests.Mapping;

public class CourtMapsTests
{
    [Fact]
    public void ToDto_ShouldMapAllMatchingScalarProperties_DirectlyAndAccurately()
    {
        // Arrange
        var court = new Court
        {
            Id = "court_center_glass",
            Name = "Center Glass Showcourt",
            SurfaceType = "Panoramic Glass",
            HourlyRate = 120.50m,
            IsIndoor = true,
            Capacity = 4,
            IsActive = true,
        };

        // Act - Call generated static mapping method
        var dto = court.ToDto();

        // Assert - Verify exact value assignment with zero reflection
        dto.Should().NotBeNull();
        dto.Id.Should().Be("court_center_glass");
        dto.Name.Should().Be("Center Glass Showcourt");
        dto.SurfaceType.Should().Be("Panoramic Glass");
        dto.HourlyRate.Should().Be(120.50m);
        dto.IsIndoor.Should().BeTrue();
        dto.Capacity.Should().Be(4);
        dto.IsActive.Should().BeTrue();
    }

    [Fact]
    public void ToDto_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        // Arrange
        Court? nullCourt = null;

        // Act & Assert
        var act = () => nullCourt!.ToDto();
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ToResponse_ShouldMapToCourtResponse_Accurately()
    {
        // Arrange
        var court = new Court
        {
            Id = "court_clay_1",
            Name = "Clay Court 1",
            SurfaceType = "Clay",
            HourlyRate = 75.00m,
            IsIndoor = false,
            Capacity = 2,
            IsActive = true,
        };

        // Act
        var response = court.ToResponse();

        // Assert
        response.Should().NotBeNull();
        response.Id.Should().Be("court_clay_1");
        response.Name.Should().Be("Clay Court 1");
        response.SurfaceType.Should().Be("Clay");
        response.HourlyRate.Should().Be(75.00m);
        response.IsIndoor.Should().BeFalse();
        response.Capacity.Should().Be(2);
        response.IsActive.Should().BeTrue();
    }

    [Fact]
    public void ToClusterDto_ShouldMapCollectionProjections_AccuratelyWithZeroReflection()
    {
        // Arrange - AstraFlow 2.3.0 collection mapping test
        var cluster = new CourtCluster
        {
            Id = "cluster_padel_west",
            Name = "West Padel Pavilion",
            SurfaceTypes = ["Glass", "Mondo Super-Turf"],
            Courts =
            [
                new Court
                {
                    Id = "c1",
                    Name = "Padel 1",
                    SurfaceType = "Glass",
                    HourlyRate = 60m,
                    IsIndoor = true,
                    Capacity = 4,
                    IsActive = true,
                },
                new Court
                {
                    Id = "c2",
                    Name = "Padel 2",
                    SurfaceType = "Mondo Super-Turf",
                    HourlyRate = 70m,
                    IsIndoor = false,
                    Capacity = 4,
                    IsActive = true,
                },
            ],
        };

        // Act - Invoke source-generated collection mapping
        var dto = cluster.ToClusterDto();

        // Assert
        dto.Should().NotBeNull();
        dto.Id.Should().Be("cluster_padel_west");
        dto.Name.Should().Be("West Padel Pavilion");
        dto.SurfaceTypes.Should().HaveCount(2);
        dto.SurfaceTypes.Should().ContainInOrder("Glass", "Mondo Super-Turf");
        dto.Courts.Should().HaveCount(2);
        dto.Courts[0].Id.Should().Be("c1");
        dto.Courts[0].Name.Should().Be("Padel 1");
        dto.Courts[1].Id.Should().Be("c2");
        dto.Courts[1].SurfaceType.Should().Be("Mondo Super-Turf");
    }

    [Fact]
    public void ToClusterDto_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        // Arrange
        CourtCluster? nullCluster = null;

        // Act & Assert
        var act = () => nullCluster!.ToClusterDto();
        act.Should().Throw<ArgumentNullException>();
    }
}
