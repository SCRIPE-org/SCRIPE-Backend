namespace Venue.Domain.Entities;

/// <summary>
/// Identifies domain entities equipped with optimistic concurrency tokens.
/// Compatible across SQL Server (native rowversion), PostgreSQL (bytea), and Oracle (RAW(16)).
/// </summary>
public interface IHasRowVersion
{
    byte[] RowVersion { get; set; }
}
