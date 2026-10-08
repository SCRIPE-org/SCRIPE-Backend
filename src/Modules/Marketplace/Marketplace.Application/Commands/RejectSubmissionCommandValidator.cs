using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for RejectSubmissionCommandValidator.
/// </summary>
public sealed class RejectSubmissionCommandValidator : AbstractValidator<RejectSubmissionCommand>
{
    public RejectSubmissionCommandValidator()
    {
            RuleFor(v => v.SubmissionId).NotEmpty();
            RuleFor(v => v.Feedback).NotEmpty().MaximumLength(200);
        }
}
