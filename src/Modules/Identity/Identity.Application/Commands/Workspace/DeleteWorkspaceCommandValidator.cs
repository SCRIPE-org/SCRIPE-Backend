using FluentValidation;

namespace Identity.Application.Commands.Workspace;

/// <summary>
/// Validator for DeleteWorkspaceCommandValidator.
/// </summary>
public sealed class DeleteWorkspaceCommandValidator : AbstractValidator<DeleteWorkspaceCommand>
{
    public DeleteWorkspaceCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
        }
}
