namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for PATCH /passkeys/{id}/name</summary>
public sealed record RenamePasskeyRequest(string NewName);
