using System;
using System.Collections.Generic;

namespace CustomFields.Application.DTOs;

/// <summary>
/// Detailed encryption health and key status for a tenant.
/// </summary>
public sealed record TenantEncryptionStatusDto(
    string Id,
    string TenantCode,
    int ActiveVersion,
    string Status,
    string ProviderType,
    DateTime? LastRotatedAt,
    string? LastRotatedBy,
    int TotalEncryptedValues,
    int UpToDateValues,
    int OutdatedValues,
    IReadOnlyList<KeyDistributionItemDto> Distribution,
    MigrationSessionDto? ActiveSession,
    bool IsPlatformKeyring = false,
    string? Algorithm = null,
    int? MinDecryptionVersion = null);

/// <summary>
/// Aggregate distribution bucket of encrypted values by platform and tenant key versions.
/// </summary>
public sealed record KeyDistributionItemDto(
    uint PlatformKeyId,
    ushort TenantKeyVersion,
    int Count,
    bool IsActiveVersion);

/// <summary>
/// Status and execution progress of a tenant cryptographic rewrap migration session.
/// </summary>
public sealed record MigrationSessionDto(
    string Id,
    uint FromPlatformKeyId,
    uint ToPlatformKeyId,
    ushort FromTenantVersion,
    ushort ToTenantVersion,
    int TotalRecords,
    int ProcessedRecords,
    int FailedRecords,
    string Status,
    DateTime? StartedAt,
    DateTime? CompletedAt,
    string? ErrorMessage,
    double ProgressPercentage);

/// <summary>
/// Audit trail entry for cryptographic operations (reveal, rotate, rewrap, decrypt).
/// </summary>
public sealed record EncryptionAuditLogDto(
    string Id,
    string TenantCode,
    string FieldDefinitionId,
    string EntityId,
    string Action,
    uint PlatformKeyId,
    ushort TenantKeyVersion,
    string? ActorId,
    string? IpAddress,
    string? UserAgent,
    DateTime Timestamp);

/// <summary>
/// Overview of global platform keyring configuration.
/// </summary>
public sealed record PlatformKeyStatusDto(
    uint ActiveKeyId,
    uint MinDecryptionVersion,
    IReadOnlyList<PlatformKeyItemDto> Keys);

/// <summary>
/// Individual platform key descriptor in the platform keyring.
/// </summary>
public sealed record PlatformKeyItemDto(
    uint KeyId,
    bool IsActive,
    bool CanDecrypt);
