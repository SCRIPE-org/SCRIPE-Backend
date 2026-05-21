namespace Identity.Application.DTOs.Menu;

/// <summary>
/// Response returned by ToggleWorkspacePinCommand.
/// Carries both the new pin state AND the backend-authoritative sort order,
/// so the frontend does not have to compute it client-side.
/// </summary>
public sealed record TogglePinResponse(
    /// <summary>True if the workspace is now pinned; false if unpinned.</summary>
    bool IsPinned,
    /// <summary>
    /// The sort order assigned by the backend (null when unpinned).
    /// Always use this value — never compute sort order client-side.
    /// </summary>
    int? PinSortOrder
);
