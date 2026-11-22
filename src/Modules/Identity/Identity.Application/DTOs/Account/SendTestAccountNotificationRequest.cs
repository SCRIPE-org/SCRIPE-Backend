using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Request payload for POST /api/v1/account/notifications/test.
/// </summary>
/// <param name="Category">Target notification category for the test alert.</param>
public sealed record SendTestAccountNotificationRequest(
    [MaxLength(32)] string? Category = "Security"
);
