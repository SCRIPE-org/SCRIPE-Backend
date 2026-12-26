using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>
/// Minimal, tenant-scoped CustomerAccount fact needed by other modules. Never Identity's CustomerAccount
/// entity — no owning-module type, EF navigation, or repository crosses this boundary.
/// </summary>
public sealed record CustomerAccountSummary(
    Guid CustomerAccountId,
    Guid TenantId,
    string Username,
    string? Email
);

/// <summary>
/// Cross-module read access to Identity's CustomerAccount aggregate.
///
/// Identity is a mandatory Wave 2B dependency (D-25): composition fails if no
/// implementation is registered — there is no permissive no-op default. A foreign or
/// non-existent <paramref name="customerAccountId"/> returns the identical NotFound outcome, so a
/// caller can never distinguish "does not exist" from "exists in another tenant"
/// (enumeration-safe).
/// </summary>
public interface ICustomerAccountReader
{
    Task<Result<CustomerAccountSummary>> GetByIdAsync(
        Guid tenantId,
        Guid customerAccountId,
        CancellationToken ct = default
    );
}
