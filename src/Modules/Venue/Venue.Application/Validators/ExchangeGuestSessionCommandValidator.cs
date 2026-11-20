using Core.Application.Idempotency;
using FluentValidation;
using Venue.Application.Commands;

namespace Venue.Application.Validators;

/// <summary>
/// Validates bearer token presence and optional idempotency key bounds for guest session exchanges.
/// </summary>
public sealed class ExchangeGuestSessionCommandValidator
    : AbstractValidator<ExchangeGuestSessionCommand>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ExchangeGuestSessionCommandValidator"/> class.
    /// </summary>
    public ExchangeGuestSessionCommandValidator()
    {
        RuleFor(x => x.Token)
            .NotEmpty()
            .WithMessage("A guest access token is required.")
            .MaximumLength(1024);
        RuleFor(x => x.IdempotencyKey)
            .MaximumLength(IdempotencyConstants.MaxKeyLength)
            .When(x => !string.IsNullOrEmpty(x.IdempotencyKey));
    }
}
