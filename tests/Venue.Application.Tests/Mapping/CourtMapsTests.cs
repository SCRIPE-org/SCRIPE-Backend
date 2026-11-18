using AstraFlow.Assertions;
using Venue.Application.Mapping;
using Venue.Domain.Entities;
using Xunit;

namespace Venue.Application.Tests.Mapping;

/// <summary>
/// Unit tests for compile-time <see cref="CourtMaps"/> projections across <see cref="Court"/> and <see cref="CourtCluster"/>.
/// </summary>
public class CourtMapsTests
{
    /// <summary>
    /// Verifies that scalar court properties map accurately to <see cref="Venue.Application.DTOs.CourtDto"/>.
    /// </summary>
    [Fact]
    public void ToDto_ShouldMapAllMatchingScalarProperties_DirectlyAndAccurately()
    {
        // Arrange
        var courtId = Guid.NewGuid();
        var court = new Court
        {
            Id = courtId,
            Name = "Center Glass Showcourt",
            SurfaceType = "Panoramic Glass",
            HourlyRate = 120.50m,
            IsIndoor = true,
            Capacity = 4,
            IsActive = true,
        };

        // Act - Call compile-time mapped extension method
        var dto = court.ToDto();

        // Assert - Verify exact value assignment with zero reflection
        dto.Should().NotBeNull();
        dto.Id.Should().Be(courtId);
        dto.Name.Should().Be("Center Glass Showcourt");
        dto.SurfaceType.Should().Be("Panoramic Glass");
        dto.HourlyRate.Should().Be(120.50m);
        dto.IsIndoor.Should().BeTrue();
        dto.Capacity.Should().Be(4);
        dto.IsActive.Should().BeTrue();
    }

    /// <summary>
    /// Verifies that passing a null court to <see cref="CourtMaps.ToDto(Court)"/> throws <see cref="ArgumentNullException"/>.
    /// </summary>
    [Fact]
    public void ToDto_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        // Arrange
        Court? nullCourt = null;

        // Act & Assert
        var act = () => nullCourt!.ToDto();
        act.Should().Throw<ArgumentNullException>();
    }

    /// <summary>
    /// Verifies that scalar court properties map accurately to <see cref="Venue.Application.DTOs.CourtResponse"/>.
    /// </summary>
    [Fact]
    public void ToResponse_ShouldMapToCourtResponse_Accurately()
    {
        // Arrange
        var courtId = Guid.NewGuid();
        var court = new Court
        {
            Id = courtId,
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
        response.Id.Should().Be(courtId);
        response.Name.Should().Be("Clay Court 1");
        response.SurfaceType.Should().Be("Clay");
        response.HourlyRate.Should().Be(75.00m);
        response.IsIndoor.Should().BeFalse();
        response.Capacity.Should().Be(2);
        response.IsActive.Should().BeTrue();
    }

    /// <summary>
    /// Verifies that <see cref="CourtMaps.ToClusterDto(CourtCluster)"/> maps encapsulated court and surface collections accurately.
    /// </summary>
    [Fact]
    public void ToClusterDto_ShouldMapCollectionProjections_AccuratelyWithZeroReflection()
    {
        // Arrange - AstraFlow 2.4.7 collection mapping test
        var clusterId = Guid.NewGuid();
        var court1Id = Guid.NewGuid();
        var court2Id = Guid.NewGuid();

        var cluster = new CourtCluster
        {
            Id = clusterId,
            Name = "West Padel Pavilion",
        };
        cluster.AddSurfaceTypes(["Glass", "Mondo Super-Turf"]);
        cluster.AddCourts(
        [
            new Court
            {
                Id = court1Id,
                Name = "Padel 1",
                SurfaceType = "Glass",
                HourlyRate = 60m,
                IsIndoor = true,
                Capacity = 4,
                IsActive = true,
            },
            new Court
            {
                Id = court2Id,
                Name = "Padel 2",
                SurfaceType = "Mondo Super-Turf",
                HourlyRate = 70m,
                IsIndoor = false,
                Capacity = 4,
                IsActive = true,
            },
        ]);

        // Act - Invoke source-generated collection mapping
        var dto = cluster.ToClusterDto();

        // Assert
        dto.Should().NotBeNull();
        dto.Id.Should().Be(clusterId);
        dto.Name.Should().Be("West Padel Pavilion");
        dto.SurfaceTypes.Should().HaveCount(2);
        dto.SurfaceTypes.Should().ContainInOrder("Glass", "Mondo Super-Turf");
        dto.Courts.Should().HaveCount(2);
        dto.Courts[0].Id.Should().Be(court1Id);
        dto.Courts[0].Name.Should().Be("Padel 1");
        dto.Courts[1].Id.Should().Be(court2Id);
        dto.Courts[1].SurfaceType.Should().Be("Mondo Super-Turf");
    }

    /// <summary>
    /// Verifies that passing a null cluster to <see cref="CourtMaps.ToClusterDto(CourtCluster)"/> throws <see cref="ArgumentNullException"/>.
    /// </summary>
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
