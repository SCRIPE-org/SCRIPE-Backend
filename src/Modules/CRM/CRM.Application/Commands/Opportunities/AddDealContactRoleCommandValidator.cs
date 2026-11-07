using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using FluentValidation;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// FluentValidation validator for <see cref="AddDealContactRoleCommand"/>.
/// </summary>
public sealed class AddDealContactRoleCommandValidator
    : AbstractValidator<AddDealContactRoleCommand>
{
    public AddDealContactRoleCommandValidator()
    {
        RuleFor(x => x.OpportunityId).NotEmpty();
        RuleFor(x => x.StakeholderRole).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Notes).MaximumLength(500);
        RuleFor(x => x.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}
