using FluentValidation;

namespace WorkManagement.Application.Commands;

/// <summary>
/// Validator for UpdateWorkItemCommandValidator.
/// </summary>
public sealed class UpdateWorkItemCommandValidator : AbstractValidator<UpdateWorkItemCommand>
{
    public UpdateWorkItemCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Title).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.Status).NotNull();
            RuleFor(v => v.Priority).NotNull();
            RuleFor(v => v.IsActive).NotNull();
            // RowVersion is commonly required for updates
            // RuleFor(v => v.RowVersion).NotEmpty();
        }
}
