using Core.Application.Abstractions;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Immediately revokes any active Sudo elevation ticket bound to the caller's current session.
/// </summary>
[NaturallyIdempotent(
    "Natural idempotency: locking an active or already-locked Sudo session leaves it locked."
)]
public sealed record LockSudoCommand : ICommand<SudoLockResponseDto>;
