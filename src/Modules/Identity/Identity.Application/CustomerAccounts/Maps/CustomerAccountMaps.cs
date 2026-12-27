using AstraFlow.Mapper;
using Identity.Application.DTOs.CustomerAccount;

namespace Identity.Application.CustomerAccounts.Maps;

/// <summary>
/// Source-generated compile-time mapper for Identity CustomerAccount using AstraFlow 2.4.7 Roslyn generator.
/// Emits zero-reflection, zero-allocation scalar property assignments.
/// </summary>
public static partial class CustomerAccountMaps
{
    /// <summary>
    /// Maps a flat <see cref="CustomerAccount"/> model to <see cref="CustomerAccountDto"/>.
    /// </summary>
    [AstraGenerateMapping]
    public static partial CustomerAccountDto ToDto(this CustomerAccount customerAccount);

    /// <summary>
    /// Query mapping helper for in-memory list consumption from domain entities.
    /// </summary>
    public static CustomerAccountDto ToDto(this Identity.Domain.Entities.CustomerAccount entity)
    {
        if (entity is null)
            throw new ArgumentNullException(nameof(entity));
        return new CustomerAccountDto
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
