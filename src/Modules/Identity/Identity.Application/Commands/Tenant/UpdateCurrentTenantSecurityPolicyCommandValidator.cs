using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Validator for <see cref="UpdateCurrentTenantSecurityPolicyCommand"/>.
/// </summary>
public sealed class UpdateCurrentTenantSecurityPolicyCommandValidator
    : AbstractValidator<UpdateCurrentTenantSecurityPolicyCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateCurrentTenantSecurityPolicyCommandValidator"/> class.
    /// </summary>
    public UpdateCurrentTenantSecurityPolicyCommandValidator()
    {
        RuleFor(v => v.RowVersion)
            .NotEmpty()
            .WithMessage(
                "A current RowVersion concurrency token is required to update tenant security policy."
            );
        RuleFor(v => v.PasswordMinLength)
            .InclusiveBetween(8, 128)
            .When(v => v.PasswordMinLength.HasValue);
        RuleFor(v => v.PasswordHistoryCount)
            .InclusiveBetween(0, 24)
            .When(v => v.PasswordHistoryCount.HasValue);
        RuleFor(v => v.PasswordExpiryDays)
            .InclusiveBetween(0, 3650)
            .When(v => v.PasswordExpiryDays.HasValue);
        RuleFor(v => v.LoginLockoutThreshold)
            .InclusiveBetween(3, 20)
            .When(v => v.LoginLockoutThreshold.HasValue);
        RuleFor(v => v.LoginLockoutMinutes)
            .InclusiveBetween(1, 1440)
            .When(v => v.LoginLockoutMinutes.HasValue);
        RuleFor(v => v.IdentityProviderMode)
            .Must(m => m is "inherit" or "custom")
            .WithMessage("IdentityProviderMode must be 'inherit' or 'custom'.")
            .When(v => v.IdentityProviderMode != null);
        RuleFor(v => v.AuthenticationMode).IsInEnum().When(v => v.AuthenticationMode.HasValue);
        RuleFor(v => v.VenueOperatorScopeMode)
            .IsInEnum()
            .When(v => v.VenueOperatorScopeMode.HasValue);
    }
}
