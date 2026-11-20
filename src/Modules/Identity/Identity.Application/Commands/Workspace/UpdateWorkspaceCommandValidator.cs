using FluentValidation;

namespace Identity.Application.Commands.Workspace;

/// <summary>
/// Validator for UpdateWorkspaceCommand.
/// </summary>
public sealed class UpdateWorkspaceCommandValidator : AbstractValidator<UpdateWorkspaceCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateWorkspaceCommandValidator"/> class.
    /// </summary>
    public UpdateWorkspaceCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
        RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Icon).MaximumLength(200).When(v => v.Icon != null);
    }
}
