using Core.Application.Idempotency;
using FluentValidation;

namespace Identity.Application.Commands.Tenant;

/// <summary>Validator for <see cref="UpdateCurrentTenantVenueScopeModeCommand"/>.</summary>
public sealed class UpdateCurrentTenantVenueScopeModeCommandValidator
    : AbstractValidator<UpdateCurrentTenantVenueScopeModeCommand>
{
    /// <summary>Initializes validation rules.</summary>
    public UpdateCurrentTenantVenueScopeModeCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(x => x.VenueOperatorScopeMode)
            .NotNull()
            .WithMessage("A valid VenueOperatorScopeMode value is required.")
            .IsInEnum()
            .WithMessage("Invalid VenueOperatorScopeMode value.");
    }
}
