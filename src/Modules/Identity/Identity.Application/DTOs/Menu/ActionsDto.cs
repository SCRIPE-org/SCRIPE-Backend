namespace Identity.Application.DTOs.Menu;

/// <summary>
/// Granular action permissions for a resource.
/// </summary>
public sealed record ActionsDto(bool CanView, bool CanCreate, bool CanUpdate, bool CanDelete);
