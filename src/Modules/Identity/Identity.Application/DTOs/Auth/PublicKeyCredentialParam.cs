namespace Identity.Application.DTOs.Auth;

/// <summary>Credential type + algorithm pair</summary>
public sealed record PublicKeyCredentialParam(string Type, int Alg);
