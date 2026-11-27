using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Partial implementation of <see cref="ImpersonateAdminCommandHandler"/> handling privilege ceiling and permission checks.
/// </summary>
public sealed partial class ImpersonateAdminCommandHandler
{
    /// <summary>
    /// Refuses impersonation of a target more privileged than the caller. Returns null
    /// when the target is within the caller's own ceiling.
    ///
    /// Four independent checks:
    /// (1) A non-super-admin cannot impersonate a super-admin (or system-protected admin).
    /// (2) The target must hold no permission the caller lacks.
    /// (3) The target must be at least as restricted as the caller, field for field.
    /// (4) The caller's permission data scope (and hierarchy capability) must dominate the target's per permission.
    /// </summary>
    private Error? CheckTargetPrivilegeCeiling(
        Identity.Domain.Entities.Admin target,
        TokenGenerationModel tokenData
    ) => AdminPrivilegeGuard.CheckTargetPrivilegeCeiling(_currentUser, target, tokenData, _l);
}
