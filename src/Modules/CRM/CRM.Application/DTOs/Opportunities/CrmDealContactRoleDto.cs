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

namespace CRM.Application.DTOs.Opportunities;

/// <summary>
/// DTO representing a stakeholder role on a deal's buying committee.
/// </summary>
public sealed record CrmDealContactRoleDto(
    string Id,
    string OpportunityId,
    string ContactPartyId,
    string StakeholderRole,
    bool IsPrimary,
    string? Notes,
    DateTime CreatedAt
);
