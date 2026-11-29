using FluentValidation;

namespace Core.Application.Features.MessageTemplates.Commands;

/// <summary>
/// Validator for ResetMessageTemplateDesignCommand.
/// </summary>
public sealed class ResetMessageTemplateDesignCommandValidator
    : AbstractValidator<ResetMessageTemplateDesignCommand>
{
    public ResetMessageTemplateDesignCommandValidator()
    {
        RuleFor(v => v.Id).NotEmpty();
    }
}
