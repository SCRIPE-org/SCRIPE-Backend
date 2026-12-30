namespace Identity.Application.DTOs.CustomerAccount;

/// <summary>
/// Filters customer accounts for bulk operations.
/// </summary>
public sealed record BulkCustomerAccountsFilterRequest(
    string? Search = null,
    bool? IsActive = null
);
