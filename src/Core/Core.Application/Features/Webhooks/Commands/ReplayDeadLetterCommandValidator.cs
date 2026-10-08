using FluentValidation;

namespace Core.Application.Features.Webhooks.Commands;

/// <summary>
/// Validator for ReplayDeadLetterCommand.
/// </summary>
public sealed class ReplayDeadLetterCommandValidator : AbstractValidator<ReplayDeadLetterCommand>
{
    public ReplayDeadLetterCommandValidator()
    {
            RuleFor(v => v.LogId).NotEmpty();
    }
}
