using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for CreateAdminCommand.
/// </summary>
public sealed class CreateAdminCommandValidator : AbstractValidator<CreateAdminCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CreateAdminCommandValidator"/> class.
    /// </summary>
    public CreateAdminCommandValidator()
    {
        RuleFor(v => v.Password)
            .NotEmpty()
            .MaximumLength(128)
            .When(v => !v.SendSetupEmail);

        RuleFor(v => v.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(200)
            .When(v => v.SendSetupEmail);

        RuleFor(v => v.Email)
            .EmailAddress()
            .MaximumLength(200)
            .When(v => !v.SendSetupEmail && !string.IsNullOrWhiteSpace(v.Email));
    }
}
