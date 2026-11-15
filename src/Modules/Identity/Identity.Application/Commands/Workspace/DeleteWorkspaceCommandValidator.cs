using FluentValidation;

namespace Identity.Application.Commands.Workspace;

/// <summary>
/// Validator for DeleteWorkspaceCommand.
/// </summary>
public sealed class DeleteWorkspaceCommandValidator : AbstractValidator<DeleteWorkspaceCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteWorkspaceCommandValidator"/> class.
    /// </summary>
    public DeleteWorkspaceCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
