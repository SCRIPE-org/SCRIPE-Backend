using FluentValidation;

namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Validator for SubmitDsrCommand.
/// </summary>
public sealed class SubmitDsrCommandValidator : AbstractValidator<SubmitDsrCommand>
{
    public SubmitDsrCommandValidator()
    {
            RuleFor(v => v.SubjectId).NotEmpty();
            RuleFor(v => v.SubjectEmail).NotEmpty().MaximumLength(200);
            RuleFor(v => v.RegulationCode).NotEmpty().MaximumLength(200);
            RuleFor(v => v.RequesterNotes).MaximumLength(2000).When(v => v.RequesterNotes != null);
    }
}
