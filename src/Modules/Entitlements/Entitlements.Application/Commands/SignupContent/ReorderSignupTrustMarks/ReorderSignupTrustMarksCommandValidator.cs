using FluentValidation;

namespace Entitlements.Application.Commands.SignupContent.ReorderSignupTrustMarks;

/// <summary>
/// Validator for ReorderSignupTrustMarksCommand.
/// </summary>
public sealed class ReorderSignupTrustMarksCommandValidator
    : AbstractValidator<ReorderSignupTrustMarksCommand>
{
    public ReorderSignupTrustMarksCommandValidator()
    {
        RuleFor(v => v.OrderedIds).NotEmpty();
    }
}
