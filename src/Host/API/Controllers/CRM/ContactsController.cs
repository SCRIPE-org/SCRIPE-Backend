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
    private readonly IIdEncryptionService _idEncryption;

    public ContactsController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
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
            OwnerTeamId: request.OwnerTeamId
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetContactById), new { id = result.Value.Id }, result.Value)
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Updates commercial contact details (primary account, title, department, notes, owner).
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
            RowVersion: request.RowVersion
        );

        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }
}

public sealed record CreateContactRequestDto(
    string PersonPartyId,
    string? PrimaryAccountId = null,
    string? JobTitleSnapshot = null,
    string? DepartmentName = null,
    string? CommercialNotes = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null
);

public sealed record UpdateContactRequestDto(
    string? PrimaryAccountId = null,
    string? JobTitleSnapshot = null,
    string? DepartmentName = null,
    string? CommercialNotes = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null,
    byte[]? RowVersion = null
);
