using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for AdminLoginCommand.
/// </summary>
public sealed class AdminLoginCommandValidator : AbstractValidator<AdminLoginCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AdminLoginCommandValidator"/> class.
    /// </summary>
    public AdminLoginCommandValidator()
    {
        RuleFor(v => v.Identifier).NotEmpty();
        RuleFor(v => v.Password).NotEmpty().MaximumLength(200);
        RuleFor(v => v.IpAddress).MaximumLength(200).When(v => v.IpAddress != null);
    }
}
