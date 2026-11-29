using FluentValidation;

namespace WorkManagement.Application.Commands;

/// <summary>
/// Validator for CreateWorkItemCommand.
/// </summary>
public sealed class CreateWorkItemCommandValidator : AbstractValidator<CreateWorkItemCommand>
{
    public CreateWorkItemCommandValidator()
    {
        RuleFor(v => v.Title).NotEmpty().MaximumLength(200);
        RuleFor(v => v.Description).MaximumLength(2000).When(v => v.Description != null);
        RuleFor(v => v.OwnerEntityTypeKey)
            .MaximumLength(200)
            .When(v => v.OwnerEntityTypeKey != null);
        RuleFor(v => v.IdempotencyKey).MaximumLength(128).When(v => v.IdempotencyKey != null);
    }
}
