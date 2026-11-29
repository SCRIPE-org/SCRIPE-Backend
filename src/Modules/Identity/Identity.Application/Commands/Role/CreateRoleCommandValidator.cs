using Core.Application.Localization;
using FluentValidation;
using Identity.Application.Services;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Validator for CreateRoleCommand.
/// </summary>
public sealed class CreateRoleCommandValidator : AbstractValidator<CreateRoleCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CreateRoleCommandValidator"/> class.
    /// </summary>
    public CreateRoleCommandValidator()
    {
        RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Code).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Priority).GreaterThanOrEqualTo(0);
        RuleFor(v => v.DescriptionEn).MaximumLength(2000).When(v => v.DescriptionEn != null);
        RuleFor(v => v.DescriptionAr).MaximumLength(2000).When(v => v.DescriptionAr != null);
        RuleFor(v => v.DefaultLandingTarget)
            .MaximumLength(LandingTargetParser.MaxTokenLength)
            .Must(LandingTargetParser.IsSyntaxValid)
            .When(v => !string.IsNullOrWhiteSpace(v.DefaultLandingTarget))
            .WithMessage("Invalid landing target format.");
        RuleFor(v => v.IsLandingEnforced)
            .Must(
                (cmd, enforced) =>
                    !enforced
                    || (
                        LandingTargetParser.TryParse(cmd.DefaultLandingTarget, out var parsed)
                        && parsed.Kind is not (LandingTargetKind.Default or LandingTargetKind.Hub)
                    )
            )
            .WithMessage(
                "Enforced landing requires a specific overview, workspace, or menu target."
            );
    }
}
