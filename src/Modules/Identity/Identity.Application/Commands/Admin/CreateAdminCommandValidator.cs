using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for <see cref="CreateAdminCommand"/> enforcing mandatory invitation email metadata.
/// </summary>
public sealed class CreateAdminCommandValidator : AbstractValidator<CreateAdminCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CreateAdminCommandValidator"/> class.
    /// </summary>
    public CreateAdminCommandValidator()
    {
        RuleFor(v => v.Username).NotEmpty().MaximumLength(100);
        RuleFor(v => v.Email).NotEmpty().EmailAddress().MaximumLength(200);
    }
}
