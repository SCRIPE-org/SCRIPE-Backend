using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.DTOs.Pipelines;
using FluentValidation;

namespace CRM.Application.Commands.Pipelines;

/// <summary>
/// Represents CreatePipelineCommandValidator in the CRM module.
/// </summary>
public sealed class CreatePipelineCommandValidator : AbstractValidator<CreatePipelineCommand>
{
    public CreatePipelineCommandValidator()
    {
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(120);
        RuleFor(x => x.NameAr).MaximumLength(120);
        RuleFor(x => x.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}
