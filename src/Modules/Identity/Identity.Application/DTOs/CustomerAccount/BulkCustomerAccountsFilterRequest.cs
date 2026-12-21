namespace Identity.Application.DTOs.CustomerAccount;

/// <summary>
/// Defines utility methods and parameters for the Bulk Users Filter Request component within the identity, billing, or system layers.
/// </summary>
public sealed record BulkCustomerAccountsFilterRequest(
    string? Search = null,
    bool? IsActive = null
);
