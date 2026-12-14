using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Single-query pin state snapshot containing active pins and total pin-history presence.
/// </summary>
public sealed record AdminWorkspacePinSnapshot(
    IReadOnlyList<AdminWorkspacePin> ActivePins,
    bool HasAnyPinHistory
);
