using System.ComponentModel.DataAnnotations;

namespace API.Controllers;

/// <summary>
/// Request DTO for <c>POST /api/v1/auth/sso/handoff</c>.
/// </summary>
/// <param name="Code">Single-use 256-bit handoff code received from the callback redirect.</param>
/// <param name="State">Single-use 256-bit handoff state bound to the redirect.</param>
public sealed record RedeemExternalAuthHandoffRequest(
    [Required] string Code,
    [Required] string State
);
