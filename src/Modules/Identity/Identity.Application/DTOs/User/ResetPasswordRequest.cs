using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.User;

/// <summary>
/// Request DTO for operator-initiated password reset link dispatch.
/// Operators never enter, generate, or receive another user's password; an optional
/// audit reason may be provided while a cryptographically random, short-lived, single-use
/// reset link is sent strictly to the target operator's verified email address.
/// </summary>
public sealed record ResetPasswordRequest([MaxLength(500)] string? Reason = null);
