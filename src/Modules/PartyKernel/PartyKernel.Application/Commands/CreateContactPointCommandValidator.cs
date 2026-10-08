using FluentValidation;

namespace PartyKernel.Application.Commands;

/// <summary>
/// Validator for CreateContactPointCommandValidator.
/// </summary>
public sealed class CreateContactPointCommandValidator : AbstractValidator<CreateContactPointCommand>
{
    public CreateContactPointCommandValidator()
    {
            RuleFor(v => v.PartyId).NotEmpty();
            RuleFor(v => v.Type).NotNull();
            RuleFor(v => v.Value).NotEmpty().MaximumLength(200);
            RuleFor(v => v.IsPrimary).NotNull();
        }
}
