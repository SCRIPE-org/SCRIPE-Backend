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
/// Request payload for adding a stakeholder role to a deal's buying committee.
/// </summary>
public sealed record AddDealContactRoleRequestDto(
    string? CanonicalContactId = null,
    string StakeholderRole = "DecisionMaker",
    bool IsPrimary = false,
    string? Notes = null
);
