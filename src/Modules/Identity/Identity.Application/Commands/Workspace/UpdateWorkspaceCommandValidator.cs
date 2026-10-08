using FluentValidation;

namespace Identity.Application.Commands.Workspace;

/// <summary>
/// Validator for UpdateWorkspaceCommand.
/// </summary>
public sealed class UpdateWorkspaceCommandValidator : AbstractValidator<UpdateWorkspaceCommand>
{
    public UpdateWorkspaceCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Icon).MaximumLength(200).When(v => v.Icon != null);
    }
}
