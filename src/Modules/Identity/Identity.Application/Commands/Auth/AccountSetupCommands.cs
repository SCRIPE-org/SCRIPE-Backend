using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validate an account setup token (public endpoint, no auth required).
/// Returns basic info so the frontend can display the setup form.
/// </summary>
public sealed record ValidateSetupTokenQuery(string Token)
    : ICommand<SetupTokenInfo>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Get custom fields and existing values for an account being set up (public endpoint, no auth required).
/// </summary>
public sealed record GetSetupAccountCustomFieldsQuery(string Token)
    : ICommand<IReadOnlyList<SetupCustomFieldDto>>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Info returned when a setup token is validated.
/// </summary>
public sealed record SetupTokenInfo(
    string AdminUsername,
    string TenantName,
    string Email,
    bool IsValid,
    string? ErrorMessage = null,
    int? PasswordMinLength = null,
    bool? PasswordRequireUppercase = null,
    bool? PasswordRequireNumber = null,
    bool? PasswordRequireSpecial = null,
    string? AdminId = null,
    string? FirstName = null,
    string? LastName = null,
    string? PhoneNumber = null,
    string? ProfileImageUrl = null,
    Guid? TenantId = null
);

/// <summary>
/// Activate an admin account by setting their password and saving custom fields (public endpoint, no auth required).
/// Consumes the one-time setup token.
/// </summary>
public sealed record ActivateAccountCommand(
    string Token,
    string Password,
    string ConfirmPassword,
    string? FirstName = null,
    string? LastName = null,
    string? PhoneNumber = null,
    string? ProfileImageUrl = null,
    Dictionary<string, object?>? CustomFieldValues = null
) : ICommand<ActivateAccountResult>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Result of account activation.
/// </summary>
public sealed record ActivateAccountResult(
    bool Success,
    string? AdminUsername = null,
    string? TenantName = null,
    string? ErrorMessage = null
);

/// <summary>
/// Resend account setup email to a tenant admin.
/// Generates a new token and invalidates the old one.
/// </summary>
public sealed record ResendAccountSetupEmailCommand(
    string AdminId // Encrypted admin ID
) : ICommand, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
