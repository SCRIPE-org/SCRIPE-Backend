using AstraFlow.Mapper;
using AstraFlow.Security;

namespace Identity.Application.Mapping;

/// <summary>
/// Compile-time source-generated DTO projection for User detail records with AstraFlow FLS redaction governance.
/// </summary>
public sealed class CustomerAccountDetailMapDto
{
    /// <summary>Gets or sets the encrypted user identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the username.</summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>Gets or sets the user's first name.</summary>
    public string? FirstName { get; set; }

    /// <summary>Gets or sets the user's last name.</summary>
    public string? LastName { get; set; }

    /// <summary>Gets or sets the user's middle name.</summary>
    public string? MiddleName { get; set; }

    /// <summary>Gets or sets the user's email address.</summary>
    [AstraSensitive]
    public string? Email { get; set; }

    /// <summary>Gets or sets whether the email address is verified.</summary>
    public bool IsEmailVerified { get; set; }

    /// <summary>Gets or sets the user's phone number.</summary>
    [AstraSensitive]
    public string? PhoneNumber { get; set; }

    /// <summary>Gets or sets whether the phone number is verified.</summary>
    public bool IsPhoneVerified { get; set; }

    /// <summary>Gets or sets the user's birth date in UTC.</summary>
    [AstraValueConverter(
        typeof(IdentityCustomerAccountMaps),
        nameof(IdentityCustomerAccountMaps.IdentityNullableDateTime)
    )]
    public DateTime? BirthDate { get; set; }

    /// <summary>Gets or sets the numeric gender code.</summary>
    [AstraValueConverter(
        typeof(IdentityCustomerAccountMaps),
        nameof(IdentityCustomerAccountMaps.IdentityNullableInt)
    )]
    public int? Gender { get; set; }

    /// <summary>Gets or sets the profile image URL.</summary>
    public string? ImageUrl { get; set; }

    /// <summary>Gets or sets the country name or code.</summary>
    public string? Country { get; set; }

    /// <summary>Gets or sets the governorate or state.</summary>
    public string? Government { get; set; }

    /// <summary>Gets or sets the city name.</summary>
    public string? City { get; set; }

    /// <summary>Gets or sets whether the user account is active.</summary>
    public bool IsActive { get; set; }

    /// <summary>Gets or sets the UTC timestamp of the last login.</summary>
    [AstraValueConverter(
        typeof(IdentityCustomerAccountMaps),
        nameof(IdentityCustomerAccountMaps.IdentityNullableDateTime)
    )]
    public DateTime? LastLoginAt { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    [AstraValueConverter(
        typeof(IdentityCustomerAccountMaps),
        nameof(IdentityCustomerAccountMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }
}
