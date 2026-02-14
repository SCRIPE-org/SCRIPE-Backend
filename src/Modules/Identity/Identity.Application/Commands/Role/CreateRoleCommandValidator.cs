using Core.Application.Localization;
using FluentValidation;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Validator for create role command
/// </summary>
public sealed class CreateRoleCommandValidator : AbstractValidator<CreateRoleCommand>
{
    public CreateRoleCommandValidator(ILocalizer l)
    {
        RuleFor(x => x.NameEn)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.nameEn"] }])
            .MaximumLength(100);

        RuleFor(x => x.NameAr)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.nameAr"] }])
            .MaximumLength(100);

        RuleFor(x => x.Code)
            .NotEmpty()
            .WithMessage(l["validation.required", new { field = l["fields.code"] }])
            .MaximumLength(50)
            .Matches("^[A-Za-z_]+$")
            .WithMessage(
                l["validation.lettersAndUnderscoresOnly", new { field = l["fields.code"] }]
            );
    }
}
