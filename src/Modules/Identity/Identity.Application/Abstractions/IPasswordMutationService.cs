using Core.Application.Common;
using Identity.Domain.Entities;
using Identity.Domain.Enums;

namespace Identity.Application.Abstractions;

/// <summary>
/// Single authoritative service for validating password changes, enforcing password history
/// and breached-password policy, updating credentials, revoking sessions, emitting audits,
/// and dispatching password-change security alerts.
/// </summary>
public interface IPasswordMutationService
{
    /// <summary>
    /// Validates a candidate password against tenant complexity, breached-password denylist,
    /// personal-identifier checks, current password hash, and <c>PasswordHistory</c>.
    /// </summary>
    Task<Result> ValidatePasswordCandidateAsync(
        PasswordPrincipalType principalType,
        Guid? principalId,
        string? currentPasswordHash,
        string newPassword,
        Guid? tenantId,
        PasswordValidationContext? context = null,
        bool checkCurrentAndHistory = true,
        CancellationToken ct = default
    );

    /// <summary>
    /// Validates, hashes, records history, updates <paramref name="user"/>, revokes prior
    /// sessions as configured, marks the revocation cache, audits, and notifies on password change.
    /// </summary>
    Task<Result<PasswordMutationOutcome>> MutateUserPasswordAsync(
        global::Identity.Domain.Entities.User user,
        string newPassword,
        PasswordMutationOptions options,
        CancellationToken ct = default
    );

    /// <summary>
    /// Validates, hashes, records history, updates <paramref name="customerAccount"/>, revokes prior
    /// sessions as configured, marks the revocation cache, audits, and notifies on password change.
    /// </summary>
    Task<Result<PasswordMutationOutcome>> MutateCustomerAccountPasswordAsync(
        CustomerAccount customerAccount,
        string newPassword,
        PasswordMutationOptions options,
        CancellationToken ct = default
    );

    /// <summary>
    /// Executes post-commit session revocation, audit logging, and password-changed notification side effects.
    /// Called automatically when <see cref="PasswordMutationOptions.CommitUnitOfWork"/> is true; callers passing
    /// <c>CommitUnitOfWork: false</c> invoke this strictly AFTER transaction commit succeeds.
    /// </summary>
    Task<DateTimeOffset?> PublishPasswordChangedSideEffectsAsync(
        PasswordPrincipalType principalType,
        Guid principalId,
        string? email,
        string displayName,
        string username,
        PasswordMutationKind kind,
        bool markRevocationCache = true,
        bool sendNotificationEmail = true,
        string? auditDetailJson = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Records the initial password hash for a newly created principal when
    /// <see cref="PasswordPolicyDto.HistoryCount"/> is positive.
    /// </summary>
    Task RecordInitialPasswordHistoryAsync(
        PasswordPrincipalType principalType,
        Guid principalId,
        string passwordHash,
        Guid? tenantId,
        CancellationToken ct = default
    );
}
