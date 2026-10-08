using FluentValidation;

namespace Entitlements.Application.Commands.SignupContent.DeleteSignupTrustMark;

/// <summary>
/// Validator for DeleteSignupTrustMarkCommand.
/// </summary>
public sealed class DeleteSignupTrustMarkCommandValidator : AbstractValidator<DeleteSignupTrustMarkCommand>
{
    public DeleteSignupTrustMarkCommandValidator()
    {
            RuleFor(v => v.Id).NotEmpty();
    }
}
