using FluentValidation;

namespace Identity.Application.Commands.Workspace;

/// <summary>
/// Validator for CreateWorkspaceCommandValidator.
/// </summary>
public sealed class CreateWorkspaceCommandValidator : AbstractValidator<CreateWorkspaceCommand>
{
    public CreateWorkspaceCommandValidator()
    {
            RuleFor(v => v.Key).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Icon).MaximumLength(200);
            RuleFor(v => v.SortOrder).NotEmpty();
        }
}
