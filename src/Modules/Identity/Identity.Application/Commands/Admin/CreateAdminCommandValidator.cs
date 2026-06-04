using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for create admin command — enforces conditional validation:
/// - Email invitation mode (SendSetupEmail=true): Email required, Password ignored
/// - Manual password mode (SendSetupEmail=false): Password required with complexity, Email optional
/// </summary>
public sealed class CreateAdminCommandValidator : AbstractValidator<CreateAdminCommand>
{
    public CreateAdminCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.Username)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.username"] }])
            .MaximumLength(100)
            .Matches("^[a-zA-Z0-9_]+$")
            .WithMessage(
                l["validation.alphanumericUnderscore", new { field = l["fields.username"] }]
            );

        // Password required only in manual mode
        When(x => !x.SendSetupEmail, () =>
        {
            RuleFor(x => x.Password)
                .NotEmpty()
                .WithMessage(l["validation.required", new { field = l["fields.password"] }])
                .MinimumLength(6)
                .WithMessage(l["validation.minLength", new { field = l["fields.password"], min = 6 }])
                .Matches("[A-Z]")
                .WithMessage(l["validation.requireUppercase"])
                .Matches("[a-z]")
                .WithMessage(l["validation.requireLowercase"])
                .Matches("[0-9]")
                .WithMessage(l["validation.requireNumber"]);
        });

        // Email required for invitation mode
        When(x => x.SendSetupEmail, () =>
        {
            RuleFor(x => x.Email)
                .NotEmpty()
                .WithMessage(l["validation.required", new { field = l["fields.email"] }])
                .EmailAddress()
                .WithMessage(l["validation.email"]);
        });

        // MustChangePassword only valid in manual password mode
        RuleFor(x => x.MustChangePassword)
            .Equal(false)
            .When(x => x.SendSetupEmail)
            .WithMessage("Force password change is only available when setting password manually");

        RuleFor(x => x)
            .Must(x =>
                (x.RoleIds != null && x.RoleIds.Count > 0)
                || (x.UserGroupIds != null && x.UserGroupIds.Count > 0)
            )
            .WithMessage(l["validation.atLeastOneRoleOrGroup"]);

        RuleFor(x => x.FirstName).MaximumLength(100);
        RuleFor(x => x.LastName).MaximumLength(100);
        RuleFor(x => x.PhoneNumber).MaximumLength(20);
    }
}
