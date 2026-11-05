using API.Extensions;
using API.Filters;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using CRM.Application.Contacts.Commands;
using CRM.Application.Contacts.DTOs;
using CRM.Application.Contacts.Queries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.CRM;

/// <summary>
/// CRM Commercial Contacts context management endpoints.
/// Governed by D4/B Row-Level Security, PartyKernel Person references, and Concurrency.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/crm/contacts")]
[BelongsToModule("CRM")]
[Resource("crm.contacts")]
[Authorize]
[EnableRateLimiting("per-user")]
public class ContactsController : ControllerBase
{
    private readonly ISender _mediator;

    public ContactsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// Gets a paged list of commercial contacts visible to caller under D4/B rules.
    /// </summary>
    [HttpGet]
    [PermissionRequired("crm.contacts.read")]
    public async Task<IActionResult> GetContacts(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? accountId = null,
        CancellationToken ct = default)
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = new GetContactsQuery(Page: page, PageSize: pageSize, Search: search, AccountId: accountId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Gets detailed commercial contact context by ID including linked primary account and opportunities.
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("crm.contacts.read")]
    public async Task<IActionResult> GetContactById(string id, CancellationToken ct = default)
    {
        var query = new GetContactByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Creates a new commercial contact projection linked to a person party.
    /// </summary>
    [HttpPost]
    [PermissionRequired("crm.contacts.create")]
    public async Task<IActionResult> CreateContact(
        [FromBody] CreateContactRequestDto request,
        CancellationToken ct = default)
    {
        var command = new CreateContactCommand(
            PersonPartyId: request.PersonPartyId,
            PrimaryAccountId: request.PrimaryAccountId,
            JobTitleSnapshot: request.JobTitleSnapshot,
            DepartmentName: request.DepartmentName,
            CommercialNotes: request.CommercialNotes,
            OwnerUserId: request.OwnerUserId,
            OwnerTeamId: request.OwnerTeamId,
            FullNameEn: request.FullNameEn,
            FullNameAr: request.FullNameAr,
            Email: request.Email,
            Phone: request.Phone
        );

        var result = await _mediator.Send(command, ct);
        return this.ToIdempotentCreatedAtActionResult(
            result,
            dto => dto.IsReplay,
            nameof(GetContactById),
            dto => new { id = dto.Id });
    }

    /// <summary>
    /// Updates commercial contact details, primary account link, and ownership with durable idempotency.
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("crm.contacts.update")]
    public async Task<IActionResult> UpdateContact(
        string id,
        [FromBody] UpdateContactRequestDto request,
        CancellationToken ct = default)
    {
        var command = new UpdateContactCommand(
            Id: id,
            PrimaryAccountId: request.PrimaryAccountId,
            JobTitleSnapshot: request.JobTitleSnapshot,
            DepartmentName: request.DepartmentName,
            CommercialNotes: request.CommercialNotes,
            OwnerUserId: request.OwnerUserId,
            OwnerTeamId: request.OwnerTeamId,
            ExpectedRowVersion: request.ExpectedRowVersion
        );

        var result = await _mediator.Send(command, ct);
        return this.ToIdempotentOkResult(result);
    }
}

/// <summary>
/// Request payload for updating an existing commercial contact reference.
/// </summary>
public sealed record UpdateContactRequestDto(
    string? PrimaryAccountId = null,
    string? JobTitleSnapshot = null,
    string? DepartmentName = null,
    string? CommercialNotes = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    string? ExpectedRowVersion = null
);

/// <summary>
/// Request payload for creating a new commercial contact reference.
/// </summary>
public sealed record CreateContactRequestDto(
    string? PersonPartyId = null,
    string? PrimaryAccountId = null,
    string? JobTitleSnapshot = null,
    string? DepartmentName = null,
    string? CommercialNotes = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    string? FullNameEn = null,
    string? FullNameAr = null,
    string? Email = null,
    string? Phone = null
);
