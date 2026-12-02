using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using FluentValidation;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// FluentValidation validator for <see cref="RemoveDealContactRoleCommand"/>.
/// </summary>
public sealed class RemoveDealContactRoleCommandValidator
    : AbstractValidator<RemoveDealContactRoleCommand>
{
    public RemoveDealContactRoleCommandValidator()
    {
        RuleFor(x => x.OpportunityId).NotEmpty();
        RuleFor(x => x.RoleId).NotEmpty();
        RuleFor(x => x.IdempotencyKey).MaximumLength(IdempotencyConstants.MaxKeyLength);
    }
}
