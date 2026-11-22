namespace Identity.Application.Commands.RecycleBin;

/// <summary>
/// Represents a single deleted entity item selected for bulk restoration.
/// </summary>
public sealed record BulkRestoreItem(string EntityType, string Id, bool RestoreAdmins = false);
