using AstraFlow.Mapper;
using Identity.Application.DTOs.User;
using UserEntity = Identity.Domain.Entities.User;

namespace Identity.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapper for <see cref="UserEntity"/> detail and list projections using AstraFlow 2.3.0 Roslyn generator.
/// </summary>
public static partial class IdentityUserMaps
{
    /// <summary>
    /// Maps a <see cref="UserDetailMapModel"/> to a <see cref="UserDetailMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial UserDetailMapDto ToDto(this UserDetailMapModel model);

    /// <summary>
    /// Maps a <see cref="UserListMapModel"/> to a <see cref="UserListMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial UserListMapDto ToListDto(this UserListMapModel model);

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
    /// Converts a domain <see cref="UserEntity"/> into a flat <see cref="UserDetailMapModel"/>.
    /// </summary>
    public static UserDetailMapModel ToDetailModel(this UserEntity entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new UserDetailMapModel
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
    /// Converts a domain <see cref="UserEntity"/> into a flat <see cref="UserListMapModel"/>.
    /// </summary>
    public static UserListMapModel ToListModel(this UserEntity entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new UserListMapModel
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
    /// Maps a domain <see cref="UserEntity"/> to <see cref="UserResponse"/> via <see cref="ToDto"/>.
    /// </summary>
    public static UserResponse ToResponse(this UserEntity entity, SecureIdMapper ids)
    {
        var dto = entity.ToDetailModel(ids).ToDto();
        return new UserResponse(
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
            dto.CreatedAt
        );
    }

    /// <summary>
    /// Maps a domain <see cref="UserEntity"/> to <see cref="UserListResponse"/> via <see cref="ToListDto"/>.
    /// </summary>
    public static UserListResponse ToListResponse(this UserEntity entity, SecureIdMapper ids)
    {
        var dto = entity.ToListModel(ids).ToListDto();
        return new UserListResponse(
            dto.Id,
            dto.Username,
            dto.FirstName,
            dto.LastName,
            dto.Email,
            dto.IsActive
        );
    }
}
