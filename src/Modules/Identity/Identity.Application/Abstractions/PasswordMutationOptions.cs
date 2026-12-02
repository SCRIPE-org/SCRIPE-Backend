namespace Identity.Application.Abstractions;

/// <summary>
/// Execution controls passed to <see cref="IPasswordMutationService"/> for password rotation and persistence.
/// </summary>
/// <param name="Kind">Originating authentication or administrative workflow.</param>
/// <param name="RequireCurrentPassword">When true, verifies <paramref name="CurrentPassword"/> against the stored hash before proceeding.</param>
/// <param name="CurrentPassword">Plaintext current password supplied by the principal when <paramref name="RequireCurrentPassword"/> is true.</param>
/// <param name="RevokeAllSessions">When true, revokes every active refresh token belonging to the principal.</param>
/// <param name="MarkRevocationCache">When true, stamps <see cref="Core.Application.Abstractions.IAccountRevocationCache"/> so stale JWTs fail immediately.</param>
/// <param name="ClearMustChangePassword">Sets <c>MustChangePassword = false</c>; pass false when an admin reset sets a temporary password requiring change.</param>
/// <param name="SetMustChangePassword">Explicit override to force <c>MustChangePassword = true</c> on the target account.</param>
/// <param name="UnlockAccount">When true, resets <c>FailedLoginAttempts = 0</c> and clears <c>LockoutEnd</c>.</param>
/// <param name="CommitUnitOfWork">When true (default), commits unit-of-work changes inside the service; pass false when participating in a caller-owned transaction.</param>
/// <param name="SendNotificationEmail">When true, sends a non-blocking <c>PasswordChanged</c> notification email after persistence.</param>
/// <param name="RecordHistory">When true, appends the previous password hash and/or new password hash into <c>PasswordHistory</c>.</param>
/// <param name="ValidationContext">Optional personal/tenant identifiers checked against password substrings.</param>
/// <param name="AuditDetailJson">Optional serialized JSON payload recorded on the security audit event.</param>
/// <param name="RevocationReason">Human-readable reason stored on revoked refresh tokens.</param>
/// <param name="AllowDuringImpersonation">Explicitly allows operation while impersonating; blocked by default.</param>
/// <param name="DetachNavigationsBeforeUpdate">When true (default), clears attached navigation references prior to <c>Repository.Update</c> to avoid EF tracking graph conflicts.</param>
public sealed record PasswordMutationOptions(
    PasswordMutationKind Kind,
    bool RequireCurrentPassword = false,
    string? CurrentPassword = null,
    bool RevokeAllSessions = true,
    bool MarkRevocationCache = true,
    bool ClearMustChangePassword = true,
    bool SetMustChangePassword = false,
    bool UnlockAccount = true,
    bool CommitUnitOfWork = true,
    bool SendNotificationEmail = true,
    bool RecordHistory = true,
    PasswordValidationContext? ValidationContext = null,
    string? AuditDetailJson = null,
    string? RevocationReason = null,
    bool AllowDuringImpersonation = false,
    bool DetachNavigationsBeforeUpdate = true
);
