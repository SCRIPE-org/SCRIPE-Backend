using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Defines the Admin Login Command Validator type in the Identity module.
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
