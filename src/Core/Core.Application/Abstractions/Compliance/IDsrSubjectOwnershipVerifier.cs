namespace Core.Application.Abstractions.Compliance;

/// <summary>
/// Result of verifying whether a DSR subject exists, which home tenant owns the subject,
/// and whether the subject is a protected administrator exempt from erasure or restriction.
/// </summary>
/// <param name="Exists">Whether an active (non-deleted) subject record exists.</param>
/// <param name="HomeTenantId">
/// The subject's home tenant identifier, or <see langword="null"/> for platform-level administrators.
/// Guest <c>TenantMembership</c> records do not confer home ownership.
/// </param>
/// <param name="IsProtectedAdmin">
/// Whether the subject is a protected administrator (<c>Admin.IsProtected</c>) who cannot be erased or restricted.
/// </param>
public sealed record DsrSubjectOwnershipResult(
    bool Exists,
    Guid? HomeTenantId,
    bool IsProtectedAdmin
);

/// <summary>
/// Cross-module contract verifying DSR subject ownership without coupling Compliance to Identity.
/// </summary>
public interface IDsrSubjectOwnershipVerifier
{
    /// <summary>
    /// Verifies subject existence, home-tenant ownership, and protected-admin status.
    /// </summary>
    /// <param name="subjectId">Target data subject identifier.</param>
    /// <param name="subjectType">Whether the subject is an Admin or an end User.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Ownership metadata for enforcing tenant and sovereign-admin DSR boundaries.</returns>
    Task<DsrSubjectOwnershipResult> VerifySubjectAsync(
        Guid subjectId,
        SubjectType subjectType,
        CancellationToken ct = default
    );
}
