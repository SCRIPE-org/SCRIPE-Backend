using Core.Application.Idempotency;
using FluentValidation;
using Identity.Application.Services;

namespace Identity.Application.Commands.Tenant;

/// <summary>Validator for <see cref="UpdateCurrentTenantOverviewLayoutCommand"/>.</summary>
public sealed class UpdateCurrentTenantOverviewLayoutCommandValidator
    : AbstractValidator<UpdateCurrentTenantOverviewLayoutCommand>
{
    /// <summary>Initializes validation rules.</summary>
    public UpdateCurrentTenantOverviewLayoutCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
        RuleFor(x => x.Payload).NotNull();
        RuleFor(x => x.Payload)
            .Custom(
                (payload, ctx) =>
                {
                    if (payload is null)
                        return;

                    var validation = OverviewLayoutPolicyHelper.ValidateAndCanonicalize(payload);
                    if (validation.IsFailure)
                        ctx.AddFailure(validation.Error.Message);
                }
            );
    }
}
