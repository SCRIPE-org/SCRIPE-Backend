using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.CustomerAccount;

/// <summary>
/// Request DTO for updating customer account profile
/// </summary>
public sealed record UpdateCustomerAccountRequest(
    [MaxLength(100)] string? FirstName,
    [MaxLength(100)] string? LastName,
    [MaxLength(100)] string? MiddleName,
    DateTime? BirthDate,
    int? Gender,
    [MaxLength(100)] string? Country,
    [MaxLength(100)] string? Government,
    [MaxLength(100)] string? City,
    string? Notes
)
{
    /// <summary>Gets or sets the optimistic concurrency token for concurrent update protection.</summary>
    public byte[]? RowVersion { get; set; }
}
