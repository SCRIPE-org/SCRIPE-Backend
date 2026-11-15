using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Validator for <see cref="CreateAccountIntegrationItemCommand"/>.
/// </summary>
public sealed class CreateAccountIntegrationItemCommandValidator
    : AbstractValidator<CreateAccountIntegrationItemCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="CreateAccountIntegrationItemCommand"/>.
    /// </summary>
    public CreateAccountIntegrationItemCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
        RuleFor(v => v.Payload.ItemType)
            .NotEmpty()
            .MaximumLength(32)
            .When(v => v.Payload is not null);
        RuleFor(v => v.Payload.Name).NotEmpty().MaximumLength(120).When(v => v.Payload is not null);
    }
}
