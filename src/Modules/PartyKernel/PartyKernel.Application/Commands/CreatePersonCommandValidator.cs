using FluentValidation;

namespace PartyKernel.Application.Commands;

public sealed class CreatePersonCommandValidator : AbstractValidator<CreatePersonCommand>
{
    public CreatePersonCommandValidator()
    {
        RuleFor(x => x.FullName)
            .Must(value => !string.IsNullOrWhiteSpace(value))
            .WithMessage("FullName is required.")
            .MaximumLength(300);
        RuleFor(x => x.DisplayName).MaximumLength(300);
        RuleFor(x => x.GivenName).MaximumLength(150);
        RuleFor(x => x.MiddleNames).MaximumLength(300);
        RuleFor(x => x.FamilyName).MaximumLength(150);
        When(
            x => !string.IsNullOrWhiteSpace(x.IdempotencyKey),
            () => RuleFor(x => x.IdempotencyKey).MaximumLength(200)
        );
    }
}
