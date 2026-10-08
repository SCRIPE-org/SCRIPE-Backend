using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for ApproveSubmissionCommand.
/// </summary>
public sealed class ApproveSubmissionCommandValidator : AbstractValidator<ApproveSubmissionCommand>
{
    public ApproveSubmissionCommandValidator()
    {
            RuleFor(v => v.SubmissionId).NotEmpty();
            RuleFor(v => v.Feedback).NotEmpty().MaximumLength(200);
    }
}
