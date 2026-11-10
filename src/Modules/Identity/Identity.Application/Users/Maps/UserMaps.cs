using AstraFlow.Mapper;
using Identity.Application.DTOs.User;

namespace Identity.Application.Users.Maps;

/// <summary>
/// Source-generated compile-time mapper for Identity User using AstraFlow 2.3.0 Roslyn generator.
/// Emits zero-reflection, zero-allocation scalar property assignments.
/// </summary>
public static partial class UserMaps
{
    /// <summary>
    /// Maps a flat <see cref="User"/> model to <see cref="UserDto"/>.
    /// </summary>
    [AstraGenerateMapping]
    public static partial UserDto ToDto(this User user);

    /// <summary>
    /// Query mapping helper for in-memory list consumption from domain entities.
    /// </summary>
    public static UserDto ToDto(this Identity.Domain.Entities.User entity)
    {
        if (entity is null)
            throw new ArgumentNullException(nameof(entity));
        return new UserDto
        {
            Username = entity.Username,
            FirstName = entity.FirstName,
            LastName = entity.LastName,
            MiddleName = entity.MiddleName,
            Email = entity.Email,
            IsEmailVerified = entity.IsEmailVerified,
            PhoneNumber = entity.PhoneNumber,
            IsPhoneVerified = entity.IsPhoneVerified,
            Country = entity.Country,
            Government = entity.Government,
            City = entity.City,
            Providers = entity.Providers,
            FailedLoginAttempts = entity.FailedLoginAttempts,
            IsTwoFactorEnabled = entity.IsTwoFactorEnabled,
            IsProcessingRestricted = entity.IsProcessingRestricted,
        };
    }
}
