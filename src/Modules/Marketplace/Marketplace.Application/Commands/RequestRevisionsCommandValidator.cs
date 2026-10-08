using FluentValidation;

namespace Marketplace.Application.Commands;

/// <summary>
/// Validator for RequestRevisionsCommand.
/// </summary>
public sealed class RequestRevisionsCommandValidator : AbstractValidator<RequestRevisionsCommand>
{
    public RequestRevisionsCommandValidator()
    {
            RuleFor(v => v.SubmissionId).NotEmpty();
            RuleFor(v => v.Feedback).NotEmpty().MaximumLength(200);
    }
}
