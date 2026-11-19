using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Commands.Opportunities;
using CRM.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using FluentValidation;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Validator for <see cref="MoveLeadStageCommand"/>.
/// </summary>
public sealed class MoveLeadStageCommandValidator : AbstractValidator<MoveLeadStageCommand>
{
    public MoveLeadStageCommandValidator()
    {
        RuleFor(x => x.LeadId).NotEmpty();
        RuleFor(x => x.TargetStageKey).NotEmpty().MaximumLength(120);
        RuleFor(x => x.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);

        RuleFor(x => x.EstimatedValue)
            .GreaterThanOrEqualTo(0m)
            .WithMessage("Estimated value cannot be negative.")
            .When(x => x.EstimatedValue.HasValue);

        RuleFor(x => x.CustomFields)
            .Must(cf => cf == null || cf.Count <= 50)
            .WithMessage("Custom fields count cannot exceed 50.")
            .Must(cf =>
                cf == null
                || !cf.Keys.Any(k =>
                    string.Equals(k, "__proto__", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(k, "constructor", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(k, "prototype", StringComparison.OrdinalIgnoreCase)
                )
            )
            .WithMessage("Custom fields contain invalid or reserved keys.");
    }
}
