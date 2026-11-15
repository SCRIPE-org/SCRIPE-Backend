using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Validator for <see cref="UpdateAccountPreferencesCommand"/>.
/// </summary>
public sealed class UpdateAccountPreferencesCommandValidator
    : AbstractValidator<UpdateAccountPreferencesCommand>
{
    private static readonly HashSet<string> AllowedToastPositions = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "top-right",
        "top-left",
        "top-center",
        "bottom-right",
        "bottom-left",
        "bottom-center",
        "top-end",
        "top-start",
        "bottom-end",
        "bottom-start",
    };

    /// <summary>
    /// Initializes validation rules for <see cref="UpdateAccountPreferencesCommand"/>.
    /// </summary>
    public UpdateAccountPreferencesCommandValidator()
    {
        RuleFor(v => v.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(v => v.Payload).NotNull();
        When(
            v => v.Payload != null && !string.IsNullOrWhiteSpace(v.Payload.ToastPosition),
            () =>
            {
                RuleFor(v => v.Payload.ToastPosition!)
                    .MaximumLength(32)
                    .Must(p => AllowedToastPositions.Contains(p.Trim()))
                    .WithMessage("Invalid toast position option.");
            }
        );
    }
}
