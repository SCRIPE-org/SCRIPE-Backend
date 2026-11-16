namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Confirmation payload returned when an administrator explicitly locks (steps down) an active Sudo session.
/// </summary>
public sealed record SudoLockResponseDto(bool Locked, DateTime LockedAtUtc);
