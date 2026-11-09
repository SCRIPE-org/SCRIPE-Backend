using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Idempotency;
using CustomFields.Application.DTOs;

namespace CustomFields.Application.Commands;

/// <summary>
/// Initializes a brand new root encryption key configuration for the tenant.
/// </summary>
public sealed record InitializeTenantEncryptionKeyCommand(string? TenantCode = null)
    : ICommand<TenantEncryptionStatusDto>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Rotates the tenant encryption key to the next version and initiates rewrap session.
/// </summary>
public sealed record RotateTenantEncryptionKeyCommand(
    string? TenantCode = null,
    bool AutoStartRewrap = true
) : ICommand<MigrationSessionDto>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Revokes the tenant encryption key, disabling further decryption of data locked to this tenant.
/// </summary>
public sealed record RevokeTenantEncryptionKeyCommand(
    string? TenantCode = null,
    string? Reason = null
) : ICommand<bool>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Manually launches or resumes an asynchronous rewrap migration for a tenant.
/// </summary>
public sealed record StartTenantRewrapMigrationCommand(
    string? TenantCode = null,
    int BatchSize = 250,
    int ThrottleDelayMs = 20
) : ICommand<MigrationSessionDto>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Cancels an active or pending background rewrap migration session.
/// </summary>
public sealed record CancelTenantRewrapMigrationCommand(string SessionId)
    : ICommand<bool>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// SuperAdmin command to initiate or resume a cluster-wide rewrap migration across all tenant keys and confidential custom field values.
/// </summary>
public sealed record StartClusterRewrapMigrationCommand(
    int? TargetPlatformKeyId = null,
    int BatchSize = 250,
    int ThrottleDelayMs = 20
) : ICommand<MigrationSessionDto>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
