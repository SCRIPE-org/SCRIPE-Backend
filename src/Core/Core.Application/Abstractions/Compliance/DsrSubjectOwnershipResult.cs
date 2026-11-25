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
