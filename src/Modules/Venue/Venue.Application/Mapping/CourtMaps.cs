using AstraFlow.Mapper;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapping definitions for Venue Court models.
/// Bridges domain entities inheriting <see cref="Core.Domain.Primitives.AuditableEntity{TId}"/>
/// through flat map models to emit zero-reflection scalar and collection projections.
/// </summary>
public static partial class CourtMaps
{
    /// <summary>
    /// Identity converter enabling compile-time <see cref="Guid"/> property assignment in AstraFlow 2.4.7 generators.
    /// </summary>
    /// <param name="value">The identifier value to preserve.</param>
    /// <returns>The unchanged <see cref="Guid"/> value.</returns>
    public static Guid IdentityGuid(Guid value) => value;

    /// <summary>
    /// Maps a flat <see cref="CourtMapModel"/> bridge to a <see cref="CourtDto"/> at compile time.
    /// </summary>
    /// <param name="model">The flat court bridge model.</param>
    /// <returns>A mapped <see cref="CourtDto"/> instance.</returns>
    [AstraGenerateMapping]
    public static partial CourtDto ToDto(this CourtMapModel model);

    /// <summary>
    /// Maps a flat <see cref="CourtMapModel"/> bridge to a <see cref="CourtResponse"/> at compile time.
    /// </summary>
    /// <param name="model">The flat court bridge model.</param>
    /// <returns>A mapped <see cref="CourtResponse"/> instance.</returns>
    [AstraGenerateMapping]
    public static partial CourtResponse ToResponse(this CourtMapModel model);

    /// <summary>
    /// Maps a flat <see cref="CourtClusterMapModel"/> bridge to a <see cref="CourtClusterDto"/>
    /// utilizing AstraFlow 2.4.7 compile-time collection projection.
    /// </summary>
    /// <param name="model">The flat court cluster bridge model.</param>
    /// <returns>A mapped <see cref="CourtClusterDto"/> instance.</returns>
    [AstraGenerateMapping]
    public static partial CourtClusterDto ToClusterDto(this CourtClusterMapModel model);

    /// <summary>
    /// Projects a <see cref="Court"/> domain entity onto a flat <see cref="CourtMapModel"/>.
    /// </summary>
    /// <param name="court">The source court domain entity.</param>
    /// <returns>A flat <see cref="CourtMapModel"/> ready for compile-time mapping.</returns>
    public static CourtMapModel ToMapModel(this Court court)
    {
        ArgumentNullException.ThrowIfNull(court);
        return new CourtMapModel
        {
            Id = court.Id,
            Name = court.Name,
            SurfaceType = court.SurfaceType,
            HourlyRate = court.HourlyRate,
            IsIndoor = court.IsIndoor,
            Capacity = court.Capacity,
            IsActive = court.IsActive,
        };
    }

    /// <summary>
    /// Projects a <see cref="CourtCluster"/> domain entity onto a flat <see cref="CourtClusterMapModel"/>.
    /// </summary>
    /// <param name="cluster">The source court cluster domain entity.</param>
    /// <returns>A flat <see cref="CourtClusterMapModel"/> ready for compile-time collection projection.</returns>
    public static CourtClusterMapModel ToMapModel(this CourtCluster cluster)
    {
        ArgumentNullException.ThrowIfNull(cluster);
        return new CourtClusterMapModel
        {
            Id = cluster.Id,
            Name = cluster.Name,
            SurfaceTypes = [.. cluster.SurfaceTypes],
            Courts = cluster.Courts.Select(ToMapModel).ToList(),
        };
    }

    /// <summary>
    /// Maps a <see cref="Court"/> domain entity to a <see cref="CourtDto"/>.
    /// Supports extension method invocation: <c>court.ToDto()</c>.
    /// </summary>
    /// <param name="court">The source court domain entity.</param>
    /// <returns>A mapped <see cref="CourtDto"/> instance.</returns>
    public static CourtDto ToDto(this Court court) => court.ToMapModel().ToDto();

    /// <summary>
    /// Maps a <see cref="Court"/> domain entity to a <see cref="CourtResponse"/>.
    /// Supports extension method invocation: <c>court.ToResponse()</c>.
    /// </summary>
    /// <param name="court">The source court domain entity.</param>
    /// <returns>A mapped <see cref="CourtResponse"/> instance.</returns>
    public static CourtResponse ToResponse(this Court court) => court.ToMapModel().ToResponse();

    /// <summary>
    /// Maps a <see cref="CourtCluster"/> domain entity to a <see cref="CourtClusterDto"/>.
    /// Supports extension method invocation: <c>cluster.ToClusterDto()</c>.
    /// </summary>
    /// <param name="cluster">The source court cluster domain entity.</param>
    /// <returns>A mapped <see cref="CourtClusterDto"/> instance.</returns>
    public static CourtClusterDto ToClusterDto(this CourtCluster cluster) =>
        cluster.ToMapModel().ToClusterDto();
}
