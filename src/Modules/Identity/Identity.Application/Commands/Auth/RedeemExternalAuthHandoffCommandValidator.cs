using FluentValidation;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Validator for <see cref="RedeemExternalAuthHandoffCommand"/> enforcing bounded single-use
/// <c>Code</c>, <c>State</c>, and optional HTTP <c>RequestOrigin</c> length.
/// </summary>
public sealed class RedeemExternalAuthHandoffCommandValidator
    : AbstractValidator<RedeemExternalAuthHandoffCommand>
{
    /// <summary>Initializes a new instance of <see cref="RedeemExternalAuthHandoffCommandValidator"/>.</summary>
    public RedeemExternalAuthHandoffCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(512);
        RuleFor(x => x.State).NotEmpty().MaximumLength(512);
        RuleFor(x => x.RequestOrigin)
            .MaximumLength(2000)
            .When(x => x.RequestOrigin is not null);
    }
}
