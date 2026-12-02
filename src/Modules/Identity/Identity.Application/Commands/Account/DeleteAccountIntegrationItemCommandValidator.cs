using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Validator for <see cref="DeleteAccountIntegrationItemCommand"/>.
/// </summary>
public sealed class DeleteAccountIntegrationItemCommandValidator
    : AbstractValidator<DeleteAccountIntegrationItemCommand>
{
    /// <summary>
    /// Initializes validation rules for <see cref="DeleteAccountIntegrationItemCommand"/>.
    /// </summary>
    public DeleteAccountIntegrationItemCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.ItemType).NotEmpty().MaximumLength(32);
        RuleFor(v => v.EncryptedItemId).NotEmpty();
    }
}
