using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// Links an external identity (from any provider) to an User or CustomerAccount.
/// One user or customer account can have multiple external logins (e.g., both Google and Azure AD).
/// Uses polymorphic FK: UserId OR CustomerAccountId — never both.
/// An external login linked to an User CANNOT be used to authenticate as a CustomerAccount, and vice versa.
/// </summary>
public class ExternalLogin : AuditableEntity<Guid>
{
    /// <summary>
    /// FK → User. Mutually exclusive with CustomerAccountId.
    /// </summary>
    public Guid? UserId { get; set; }

    /// <summary>
    /// FK → CustomerAccount. Mutually exclusive with UserId.
    /// </summary>
    public Guid? CustomerAccountId { get; set; }

    /// <summary>
    /// Provider identifier: "google", "facebook", "apple", "microsoft", "azure-ad", "okta", etc.
    /// For built-in social providers, matches the lowercase provider name.
    /// For custom OIDC providers, matches the IdentityProvider.Slug.
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string ProviderName { get; set; } = null!;

    /// <summary>
    /// The user's unique ID in the external system (the "sub" claim in OIDC).
    /// Combined with ProviderName, this uniquely identifies an external identity.
    /// </summary>
    [Required]
    [AuditRedacted]
    [MaxLength(500)]
    public string ProviderKey { get; set; } = null!;

    /// <summary>
    /// Email address from the external provider. Used for initial matching
    /// against pre-provisioned User/CustomerAccount accounts.
    /// </summary>
    [AuditRedacted]
    [MaxLength(200)]
    public string? Email { get; set; }

    /// <summary>
    /// Display name from the external provider (for UI display purposes).
    /// </summary>
    [AuditRedacted]
    [MaxLength(200)]
    public string? DisplayName { get; set; }

    /// <summary>
    /// FK → IdentityProvider configuration.
    /// Null for built-in social providers (Google, Facebook, Apple, Microsoft).
    /// Set for custom OIDC/SAML providers configured per-tenant.
    /// </summary>
    public Guid? IdentityProviderId { get; set; }

    /// <summary>
    /// When this external identity was linked to the User/CustomerAccount.
    /// </summary>
    public DateTime LinkedAt { get; set; }

    /// <summary>
    /// When this external identity was last used to authenticate.
    /// </summary>
    public DateTime? LastUsedAt { get; set; }

    // Navigation
    /// <summary>Navigation property to the linked operator, if any.</summary>
    public virtual global::Identity.Domain.Entities.User? User { get; set; }

    /// <summary>Navigation property to the linked end user, if any.</summary>
    public virtual CustomerAccount? CustomerAccount { get; set; }

    /// <summary>Navigation property to the external identity provider configuration.</summary>
    public virtual IdentityProvider? IdentityProvider { get; set; }
}
