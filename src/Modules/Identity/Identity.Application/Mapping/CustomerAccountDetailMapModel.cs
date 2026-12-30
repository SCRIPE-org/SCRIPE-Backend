namespace Identity.Application.Mapping;

/// <summary>
/// Flat customer account detail projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class CustomerAccountDetailMapModel
{
    /// <summary>Gets or sets the encrypted customer account identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the username.</summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>Gets or sets the customer's first name.</summary>
    public string? FirstName { get; set; }

    /// <summary>Gets or sets the customer's last name.</summary>
    public string? LastName { get; set; }

    /// <summary>Gets or sets the customer's middle name.</summary>
    public string? MiddleName { get; set; }

    /// <summary>Gets or sets the customer account's email address.</summary>
    public string? Email { get; set; }

    /// <summary>Gets or sets whether the email address is verified.</summary>
    public bool IsEmailVerified { get; set; }

    /// <summary>Gets or sets the customer account's phone number.</summary>
    public string? PhoneNumber { get; set; }

    /// <summary>Gets or sets whether the phone number is verified.</summary>
    public bool IsPhoneVerified { get; set; }

    /// <summary>Gets or sets the customer's birth date in UTC.</summary>
    public DateTime? BirthDate { get; set; }

    /// <summary>Gets or sets the numeric gender code.</summary>
    public int? Gender { get; set; }

    /// <summary>Gets or sets the profile image URL.</summary>
    public string? ImageUrl { get; set; }

    /// <summary>Gets or sets the country name or code.</summary>
    public string? Country { get; set; }

    /// <summary>Gets or sets the governorate or state.</summary>
    public string? Government { get; set; }

    /// <summary>Gets or sets the city name.</summary>
    public string? City { get; set; }

    /// <summary>Gets or sets whether the customer account is active.</summary>
    public bool IsActive { get; set; }

    /// <summary>Gets or sets the UTC timestamp of the last login.</summary>
    public DateTime? LastLoginAt { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    public DateTime CreatedAt { get; set; }
}
