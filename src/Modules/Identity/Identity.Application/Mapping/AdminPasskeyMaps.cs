using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapper for <see cref="AdminPasskey"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class AdminPasskeyMaps
{
    /// <summary>
    /// Maps an <see cref="AdminPasskeyMapModel"/> to <see cref="AdminPasskeyMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial AdminPasskeyMapDto ToDto(this AdminPasskeyMapModel model);

    /// <summary>
    /// Identity converter for <see cref="DateTime"/>.
    /// </summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>
    /// Identity converter for nullable <see cref="DateTime"/>.
    /// </summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>
    /// Converts an <see cref="AdminPasskey"/> entity into an <see cref="AdminPasskeyMapModel"/>.
    /// </summary>
    public static AdminPasskeyMapModel ToModel(this AdminPasskey entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return ToModel(entity, ids.Encrypt(entity.Id));
    }

    /// <summary>
    /// Converts an <see cref="AdminPasskey"/> entity into an <see cref="AdminPasskeyMapModel"/> using <see cref="IIdEncryptionService"/>.
    /// </summary>
    public static AdminPasskeyMapModel ToModel(
        this AdminPasskey entity,
        IIdEncryptionService idEncryptionService
    )
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(idEncryptionService);

        return ToModel(entity, idEncryptionService.Encrypt(entity.Id));
    }

    private static AdminPasskeyMapModel ToModel(AdminPasskey entity, string encryptedId) =>
        new()
        {
            Id = encryptedId,
            DeviceName = entity.DeviceName,
            MaskedIdentifier = PasskeyAaguidCatalog.MaskCredentialId(entity.CredentialId),
            CreatedAt = entity.CreatedAt,
            LastUsedAt = entity.LastUsedAt,
            Transports = entity.Transports,
            IsDiscoverable = entity.IsDiscoverable,
            Aaguid = entity.Aaguid,
            ModelName = PasskeyAaguidCatalog.ResolveVendorName(entity.Aaguid),
            AttachmentMode = entity.AttachmentMode,
            DeviceType = entity.DeviceType,
            IsBackedUp = entity.IsBackedUp,
        };

    /// <summary>
    /// Maps an <see cref="AdminPasskey"/> entity into a <see cref="PasskeyListResponse"/> via compile-time <see cref="ToDto"/>.
    /// </summary>
    public static PasskeyListResponse ToResponse(this AdminPasskey entity, SecureIdMapper ids) =>
        ProjectToResponse(entity.ToModel(ids).ToDto());

    /// <summary>
    /// Maps an <see cref="AdminPasskey"/> entity into a <see cref="PasskeyListResponse"/> via compile-time <see cref="ToDto"/>.
    /// </summary>
    public static PasskeyListResponse ToResponse(
        this AdminPasskey entity,
        IIdEncryptionService idEncryptionService
    ) => ProjectToResponse(entity.ToModel(idEncryptionService).ToDto());

    private static PasskeyListResponse ProjectToResponse(AdminPasskeyMapDto dto) =>
        new(
            Id: dto.Id,
            DeviceName: dto.DeviceName,
            CredentialIdMasked: dto.MaskedIdentifier,
            CreatedAt: dto.CreatedAt,
            LastUsedAt: dto.LastUsedAt,
            Transports: dto.Transports,
            IsDiscoverable: dto.IsDiscoverable,
            Aaguid: dto.Aaguid,
            ModelName: dto.ModelName,
            AttachmentMode: dto.AttachmentMode,
            DeviceType: dto.DeviceType,
            IsBackedUp: dto.IsBackedUp
        );
}
