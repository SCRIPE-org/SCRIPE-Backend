using FluentValidation;

namespace PartyKernel.Application.Commands;

public sealed class CreateOrganizationCommandValidator
    : AbstractValidator<CreateOrganizationCommand>
{
    public CreateOrganizationCommandValidator()
    {
        RuleFor(x => x.LegalName)
            .Must(value => !string.IsNullOrWhiteSpace(value))
            .WithMessage("LegalName is required.")
            .MaximumLength(300);
        RuleFor(x => x.DisplayName).MaximumLength(300);
        When(
            x => !string.IsNullOrWhiteSpace(x.IdempotencyKey),
            () =>
                RuleFor(x => x.IdempotencyKey)
                    .Must(value => !string.IsNullOrWhiteSpace(value))
                    .MaximumLength(200)
        );
    }
}
