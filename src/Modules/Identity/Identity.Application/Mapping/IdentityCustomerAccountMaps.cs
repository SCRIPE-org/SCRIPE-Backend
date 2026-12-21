using AstraFlow.Mapper;
using Identity.Application.DTOs.CustomerAccount;
using CustomerAccountEntity = Identity.Domain.Entities.CustomerAccount;

namespace Identity.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapper for <see cref="CustomerAccountEntity"/> detail and list projections using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class IdentityCustomerAccountMaps
{
    /// <summary>
    /// Maps a <see cref="CustomerAccountDetailMapModel"/> to a <see cref="CustomerAccountDetailMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial CustomerAccountDetailMapDto ToDto(
        this CustomerAccountDetailMapModel model
    );

    /// <summary>
    /// Maps a <see cref="CustomerAccountListMapModel"/> to a <see cref="CustomerAccountListMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial CustomerAccountListMapDto ToListDto(
        this CustomerAccountListMapModel model
    );

    /// <summary>
    /// Identity converter for <see cref="DateTime"/>.
    /// </summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>
    /// Identity converter for nullable <see cref="DateTime"/>.
    /// </summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>
    /// Identity converter for nullable <see cref="int"/>.
    /// </summary>
    public static int? IdentityNullableInt(int? value) => value;

    /// <summary>
    /// Converts a domain <see cref="CustomerAccountEntity"/> into a flat <see cref="CustomerAccountDetailMapModel"/>.
    /// </summary>
    public static CustomerAccountDetailMapModel ToDetailModel(
        this CustomerAccountEntity entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new CustomerAccountDetailMapModel
        {
            Id = ids.Encrypt(entity.Id),
            Username = entity.Username,
            FirstName = entity.FirstName,
            LastName = entity.LastName,
            MiddleName = entity.MiddleName ?? string.Empty,
            Email = entity.Email,
            IsEmailVerified = entity.IsEmailVerified,
            PhoneNumber = entity.PhoneNumber ?? string.Empty,
            IsPhoneVerified = entity.IsPhoneVerified,
            BirthDate = entity.BirthDate,
            Gender = (int?)entity.Gender,
            ImageUrl = entity.ImagePath ?? string.Empty,
            Country = entity.Country ?? string.Empty,
            Government = entity.Government ?? string.Empty,
            City = entity.City ?? string.Empty,
            IsActive = entity.IsActive,
            LastLoginAt = entity.LastLoginAt,
            CreatedAt = entity.CreatedAt,
        };
    }

    /// <summary>
    /// Converts a domain <see cref="CustomerAccountEntity"/> into a flat <see cref="CustomerAccountListMapModel"/>.
    /// </summary>
    public static CustomerAccountListMapModel ToListModel(
        this CustomerAccountEntity entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new CustomerAccountListMapModel
        {
            Id = ids.Encrypt(entity.Id),
            Username = entity.Username,
            FirstName = entity.FirstName,
            LastName = entity.LastName,
            Email = entity.Email,
            IsActive = entity.IsActive,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="CustomerAccountEntity"/> to <see cref="CustomerAccountResponse"/> via <see cref="ToDto"/>.
    /// </summary>
    public static CustomerAccountResponse ToResponse(
        this CustomerAccountEntity entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToDetailModel(ids).ToDto();
        return new CustomerAccountResponse(
            dto.Id,
            dto.Username,
            dto.FirstName,
            dto.LastName,
            dto.MiddleName,
            dto.Email,
            dto.IsEmailVerified,
            dto.PhoneNumber,
            dto.IsPhoneVerified,
            dto.BirthDate,
            dto.Gender,
            dto.ImageUrl,
            dto.Country,
            dto.Government,
            dto.City,
            dto.IsActive,
            dto.LastLoginAt,
            dto.CreatedAt,
            ids.Encrypt(entity.TenantId)
        );
    }

    /// <summary>
    /// Maps a domain <see cref="CustomerAccountEntity"/> to <see cref="CustomerAccountListResponse"/> via <see cref="ToListDto"/>.
    /// </summary>
    public static CustomerAccountListResponse ToListResponse(
        this CustomerAccountEntity entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToListModel(ids).ToListDto();
        return new CustomerAccountListResponse(
            dto.Id,
            dto.Username,
            dto.FirstName,
            dto.LastName,
            dto.Email,
            dto.IsActive
        );
    }
}
