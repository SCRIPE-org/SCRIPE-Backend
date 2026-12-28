using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.CustomerAccount;

/// <summary>
/// Request DTO for creating a new customer account (registration)
/// </summary>
public sealed record CreateCustomerAccountRequest(
    [Required] [MaxLength(100)] string Username,
    [Required] [MinLength(6)] string Password,
    [EmailAddress] [MaxLength(100)] string? Email,
    [Phone] [MaxLength(20)] string? PhoneNumber
);
