using Compliance.Application.Commands.Consent;
using Compliance.Application.Commands.DataInventory;
using Compliance.Application.Commands.Dsr;
using Compliance.Application.Commands.Regulations;
using Compliance.Application.Commands.Reports;
using Compliance.Application.Commands.Retention;
using Compliance.Domain.Enums;
using FluentValidation;

namespace Compliance.Application.Validators;

/// <summary>
/// Defines utility methods and parameters for the Create Retention Policy Command Validator component within the identity, billing, or system layers.
/// </summary>
public class CreateRetentionPolicyCommandValidator : AbstractValidator<CreateRetentionPolicyCommand>
{
    public CreateRetentionPolicyCommandValidator()
    {
        // TenantId is intentionally unvalidated here: null is a legitimate request for a
        // global/system-level template (RetentionPolicy.TenantId), reachable only by a genuine
        // platform-level caller since the feature-check pipeline behavior rejects any other
        // no-tenant caller upstream. A NotEmpty() rule on this nullable field would reject that
        // null before the handler's Pattern-B quota skip ever runs, re-breaking the fix. The
        // field is never client-supplied (the controller derives it from the authenticated
        // context), so there is no untrusted input to validate here.

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Policy name is required.")
            .MaximumLength(200).WithMessage("Policy name must not exceed 200 characters.");

        RuleFor(x => x.Category)
            .NotEmpty().WithMessage("Data category is required.")
            .Must(c => Enum.TryParse<RetentionCategory>(c, true, out _))
            .WithMessage($"Data category must be one of: {string.Join(", ", Enum.GetNames<RetentionCategory>())}.");

        RuleFor(x => x.RetentionDays)
            .GreaterThan(0).WithMessage("Retention days must be a positive number.")
            .LessThanOrEqualTo(36500).WithMessage("Retention period cannot exceed 100 years (36500 days).");

        RuleFor(x => x.ExpiryAction)
            .NotEmpty().WithMessage("Expiry action is required.")
            .MaximumLength(50).WithMessage("Expiry action must not exceed 50 characters.");
    }
}

/// <summary>
/// Defines utility methods and parameters for the Update Retention Policy Command Validator component within the identity, billing, or system layers.
/// </summary>
public class UpdateRetentionPolicyCommandValidator : AbstractValidator<UpdateRetentionPolicyCommand>
{
    public UpdateRetentionPolicyCommandValidator()
    {
        RuleFor(x => x.TenantId)
            .NotEmpty().WithMessage("Tenant ID is required.");

        RuleFor(x => x.PolicyId)
            .NotEmpty().WithMessage("Policy ID is required.");

        RuleFor(x => x.RetentionDays)
            .GreaterThan(0).WithMessage("Retention days must be a positive number.")
            .LessThanOrEqualTo(36500).WithMessage("Retention period cannot exceed 100 years (36500 days).");

        RuleFor(x => x.ExpiryAction)
            .NotEmpty().WithMessage("Expiry action is required.")
            .MaximumLength(50).WithMessage("Expiry action must not exceed 50 characters.");
    }
}
