using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Auth;

/// <summary>Request body for PATCH /passkeys/{id}/name</summary>
public sealed record RenamePasskeyRequest([Required, MaxLength(200)] string NewName);
