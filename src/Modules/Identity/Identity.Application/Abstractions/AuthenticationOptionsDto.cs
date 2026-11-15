namespace Identity.Application.Abstractions;

/// <summary>
/// Authentication options returned by <see cref="IWebAuthnService.BeginAuthenticationAsync"/>.
/// </summary>
/// <param name="RpId">The relying party identifier.</param>
/// <param name="Timeout">Ceremony timeout in milliseconds.</param>
/// <param name="UserVerification">User verification requirement.</param>
public sealed record AuthenticationOptionsDto(string RpId, int Timeout, string UserVerification);
