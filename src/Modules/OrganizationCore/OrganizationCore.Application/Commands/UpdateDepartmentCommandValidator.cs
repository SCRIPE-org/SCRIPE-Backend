using System.Text.RegularExpressions;
using FluentValidation;

namespace OrganizationCore.Application.Commands;

/// <summary>
/// Validator for UpdateDepartmentCommand.
/// </summary>
public sealed class UpdateDepartmentCommandValidator : AbstractValidator<UpdateDepartmentCommand>
{
    private static readonly Regex CodePattern = new(
        "^[A-Za-z0-9][A-Za-z0-9_-]*$",
        RegexOptions.Compiled
    );

    public UpdateDepartmentCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.BranchId).NotEmpty();

        RuleFor(v => v)
            .Must(v => !string.IsNullOrWhiteSpace(v.NameEn) || !string.IsNullOrWhiteSpace(v.Name))
            .WithMessage("Department name is required.");

        RuleFor(v => v.Name).MaximumLength(200).When(v => v.Name != null);

        RuleFor(v => v.NameEn).MaximumLength(200).When(v => v.NameEn != null);

        RuleFor(v => v.NameAr).MaximumLength(200).When(v => v.NameAr != null);

        RuleFor(v => v.Description).MaximumLength(500).When(v => v.Description != null);

        RuleFor(v => v.Code)
            .NotEmpty()
            .WithMessage("Department code is required.")
            .When(v =>
                v.Code != null
                || !string.IsNullOrWhiteSpace(v.NameEn)
                || !string.IsNullOrWhiteSpace(v.NameAr)
            );

        RuleFor(v => v.Code)
            .MaximumLength(50)
            .Must(c => CodePattern.IsMatch(c!.Trim()))
            .WithMessage(
                "Department code may only contain letters, numbers, hyphens, and underscores, and must start with a letter or number."
            )
            .When(v => !string.IsNullOrWhiteSpace(v.Code));
    }
}
