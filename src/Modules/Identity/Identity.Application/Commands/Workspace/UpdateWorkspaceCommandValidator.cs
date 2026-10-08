using FluentValidation;

namespace Identity.Application.Commands.Workspace;

/// <summary>
/// Validator for UpdateWorkspaceCommandValidator.
/// </summary>
public sealed class UpdateWorkspaceCommandValidator : AbstractValidator<UpdateWorkspaceCommand>
{
    public UpdateWorkspaceCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
            RuleFor(v => v.NameEn).NotEmpty().MaximumLength(200);
            RuleFor(v => v.NameAr).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Icon).MaximumLength(200);
            RuleFor(v => v.SortOrder).NotEmpty();
            RuleFor(v => v.IsEnabled).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
