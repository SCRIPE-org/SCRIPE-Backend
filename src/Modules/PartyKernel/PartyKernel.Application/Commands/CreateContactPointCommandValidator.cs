using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for CreateContactPointCommand.
/// </summary>
public sealed class CreateContactPointCommandValidator : AbstractValidator<CreateContactPointCommand>
{
    public CreateContactPointCommandValidator()
    {
        RuleFor(v => v.PartyId).NotEmpty();
        RuleFor(v => v.Type).IsInEnum();
        RuleFor(v => v.Value).NotEmpty().MaximumLength(300);
        When(v => !string.IsNullOrWhiteSpace(v.IdempotencyKey), () =>
            RuleFor(v => v.IdempotencyKey)
                .NotEmpty()
                .MaximumLength(200));
    }
}
