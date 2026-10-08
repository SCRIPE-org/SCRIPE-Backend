using FluentValidation;

namespace WorkManagement.Application.Commands;

/// <summary>
/// Validator for CreateWorkItemCommandValidator.
/// </summary>
public sealed class CreateWorkItemCommandValidator : AbstractValidator<CreateWorkItemCommand>
{
    public CreateWorkItemCommandValidator()
    {
            RuleFor(v => v.Title).NotEmpty().MaximumLength(200);
            RuleFor(v => v.Description).MaximumLength(200);
            RuleFor(v => v.Status).NotNull();
            RuleFor(v => v.Priority).NotNull();
            RuleFor(v => v.OwnerEntityTypeKey).MaximumLength(200);
        }
}
