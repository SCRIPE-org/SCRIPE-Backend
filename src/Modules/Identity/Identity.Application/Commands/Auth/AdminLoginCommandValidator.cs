using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Defines utility methods and parameters for the Admin Login Command Validator component within the identity, billing, or system layers.
/// </summary>
public sealed class AdminLoginCommandValidator : AbstractValidator<AdminLoginCommand>
{
    public AdminLoginCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.Identifier)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.username"] }])
            .MaximumLength(100);

        RuleFor(x => x.Password)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.password"] }])
            .MinimumLength(6)
            .WithMessage(l["validation.minLength", new { field = l["fields.password"], min = 6 }]);
    }
}
