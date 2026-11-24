namespace Core.Application.Abstractions.Compliance;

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
