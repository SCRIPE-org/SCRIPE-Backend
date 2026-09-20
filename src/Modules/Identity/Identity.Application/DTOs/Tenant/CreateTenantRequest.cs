using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Request DTO for creating a tenant via the multi-step stepper.
/// Step 1: Tenant info + permissions
/// Step 2: Admin setup (email + username)
/// Step 3: Edition & billing
/// </summary>
public sealed record CreateTenantRequest(
    // Step 1: Tenant Info
    [Required][MaxLength(200)] string Name,
    [Required][MaxLength(50)] string Code,
    string? ParentTenantId,
    [MaxLength(500)] string? Description,
    [MaxLength(500)] string? Address,
    List<string>? AvailablePermissionIds,

    // Step 2: Admin Setup
    [Required][MaxLength(200)][EmailAddress] string AdminEmail,
    [MaxLength(50)] string? AdminUsername,    // null = auto-generate "{code}_admin"

    // Step 3: Edition & Billing
    string? EditionId,               // Encrypted edition ID
    string? SubscriptionType,        // Monthly/Yearly/Lifetime/Trial
    string? Currency,                // USD, EUR, etc.
    string? PromotionId,             // Encrypted promotion ID
    string? PromoCode,               // Promo code string
    bool SkipPayment = false,        // Admin override — skip payment processing

    // Step 4: Geographic Location & Timezone (Approach 1)
    [MaxLength(2)] string? CountryCode = null,
    [MaxLength(50)] string? TimeZone = null,

    // Step 5: Operational Archetype / Organization Category (Option B)
    [MaxLength(50)] string? OrganizationType = null,

    // Step 6: Administrator Name & Phone
    [MaxLength(100)] string? AdminFirstName = null,
    [MaxLength(100)] string? AdminLastName = null,
    [MaxLength(20)] string? AdminPhoneNumber = null,
    [MaxLength(20)] string? AdminPhone = null,

    // Step 7: Administrator Custom Field Values
    Dictionary<string, object?>? AdminCustomFieldValues = null
);
