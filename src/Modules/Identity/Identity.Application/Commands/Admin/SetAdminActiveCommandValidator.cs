using FluentValidation;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Validator for SetAdminActiveCommandValidator.
/// </summary>
public sealed class SetAdminActiveCommandValidator : AbstractValidator<SetAdminActiveCommand>
{
    public SetAdminActiveCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IsActive).NotNull();
        }
}
