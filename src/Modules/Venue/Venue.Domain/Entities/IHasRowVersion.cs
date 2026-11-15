namespace Venue.Domain.Entities;

/// <summary>
/// Identifies domain entities equipped with optimistic concurrency tokens.
/// Compatible across SQL Server (native rowversion), PostgreSQL (bytea), and Oracle (RAW(16)).
/// </summary>
public interface IHasRowVersion
{
    /// <summary>
    /// Gets or sets the optimistic concurrency token for this entity.
    /// </summary>
    byte[] RowVersion { get; set; }
}
