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
        RuleFor(x => x.TenantId)
            .NotEmpty().WithMessage("Tenant ID is required.");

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
