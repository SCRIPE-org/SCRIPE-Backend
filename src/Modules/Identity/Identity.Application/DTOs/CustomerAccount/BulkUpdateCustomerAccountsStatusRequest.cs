using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.CustomerAccount;

/// <summary>
/// Request DTO for bulk updating customer account status
/// </summary>
public sealed record BulkUpdateCustomerAccountsStatusRequest(
    [Required] bool IsActive,
    IEnumerable<Guid>? Ids = null,
    string? Search = null,
    bool? CurrentStatus = null
);
