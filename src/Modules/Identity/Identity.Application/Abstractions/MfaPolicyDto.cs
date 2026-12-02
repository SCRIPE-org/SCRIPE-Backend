namespace Identity.Application.Abstractions;

/// <summary>
/// Effective multi-factor enforcement policy reconciled between tenant configuration and edition entitlements.
/// </summary>
/// <param name="Require2FA">Whether 2FA enrollment is mandatory for the resolved scope.</param>
public sealed record MfaPolicyDto(bool Require2FA);
