using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Request DTO for administrator-initiated password reset link dispatch.
/// Administrators never enter, generate, or receive another user's password; an optional
/// audit reason may be provided while a cryptographically random, short-lived, single-use
/// reset link is sent strictly to the target administrator's verified email address.
/// </summary>
public sealed record ResetPasswordRequest([MaxLength(500)] string? Reason = null);
