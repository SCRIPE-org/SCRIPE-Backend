namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Confirmation payload returned when an operator explicitly locks (steps down) an active Sudo session.
/// </summary>
public sealed record SudoLockResponseDto(bool Locked, DateTime LockedAtUtc);
