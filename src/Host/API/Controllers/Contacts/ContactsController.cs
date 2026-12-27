using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Contacts.Application.Commands;
using Contacts.Application.DTOs;
using Contacts.Application.Queries;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers.Contacts;

/// <summary>
/// Contact management endpoints
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/contacts")]
[BelongsToModule("Contacts")]
[Tags("Contacts")]
[API.Filters.Resource("contacts")]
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
    /// Get paginated list of contacts
    /// </summary>
    [HttpGet]
    [PermissionRequired("contacts.view")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? type = null,
        [FromQuery] string? sortBy = null,
        CancellationToken ct = default
    )
    {
        PaginationBounds.Normalize(ref page, ref pageSize);

        var query = new GetContactsQuery(page, pageSize, search, type, sortBy);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Index one bounded batch of existing Contact names for shared entity lookup. Platform-operator
    /// authorization is enforced by the command handler; repeat until complete is true.
    /// </summary>
    [HttpPost("search-index/backfill")]
    [OperationalUserOnly]
    public async Task<IActionResult> BackfillSearchIndex(
        [FromQuery] int batchSize = 200,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new BackfillContactLookupSearchTermsCommand(batchSize), ct);
        return result.IsSuccess
            ? Ok(new { updated = result.Value, complete = result.Value == 0 })
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get contact by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("contacts.view")]
    public async Task<IActionResult> GetById(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var query = new GetContactByIdQuery(id);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get a tenant-scoped Contact with its safe typed profile projection.
    /// </summary>
    [HttpGet("{id}/profile")]
    [PermissionRequired("contacts.view")]
    public async Task<IActionResult> GetProfile(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetContactProfileByIdQuery(id), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Search safe Person summaries for contact selection. Results contain encrypted canonical
    /// Contact IDs and are always restricted to the authenticated tenant.
    /// </summary>
    [HttpGet("people/lookup")]
    [API.Filters.Resource("person-profiles")]
    [PermissionRequired("contacts.view")]
    [PermissionRequired("person-profiles.view")]
    public async Task<IActionResult> LookupPeople(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        CancellationToken ct = default
    )
    {
        PaginationBounds.Normalize(ref page, ref pageSize);
        var result = await _mediator.Send(
            new GetContactLookupQuery(
                global::Contacts.Domain.Enums.ContactType.Person,
                page,
                pageSize,
                search
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Search safe Organization summaries for contact selection.</summary>
    [HttpGet("organizations/lookup")]
    [API.Filters.Resource("organization-profiles")]
    [PermissionRequired("contacts.view")]
    [PermissionRequired("organization-profiles.view")]
    public async Task<IActionResult> LookupOrganizations(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        CancellationToken ct = default
    )
    {
        PaginationBounds.Normalize(ref page, ref pageSize);
        var result = await _mediator.Send(
            new GetContactLookupQuery(
                global::Contacts.Domain.Enums.ContactType.Organization,
                page,
                pageSize,
                search
            ),
            ct
        );
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Read aggregate-only integrity counts for active Contact/profile records in the caller's tenant.
    /// </summary>
    [HttpGet("integrity-audit")]
    [PermissionRequired("contacts.view")]
    public async Task<IActionResult> GetIntegrityAudit(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetContactIdentityAuditQuery(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Create an Organization and its Contact identity atomically.
    /// </summary>
    [HttpPost("organizations")]
    [API.Filters.Resource("organization-profiles")]
    [PermissionRequired("contacts.create")]
    [PermissionRequired("organization-profiles.create")]
    public async Task<IActionResult> CreateOrganization(
        [FromBody] CreateOrganizationRequest request,
        CancellationToken ct = default
    )
    {
        var displayName = string.IsNullOrWhiteSpace(request.DisplayName)
            ? request.LegalName
            : request.DisplayName;
        var result = await _mediator.Send(
            new OrganizationCreateWireCommand(request.LegalName, displayName, request.TaxId),
            ct
        );
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        var encryptedId = result.Value;
        return this.ToIdempotentCreatedAtActionResult(
            result,
            nameof(GetProfile),
            new { id = encryptedId },
            new
            {
                id = encryptedId,
                type = "Organization",
                displayName,
                legalName = request.LegalName,
            }
        );
    }

    /// <summary>Update an Organization's canonical legal name, display name, and tax identifier.</summary>
    [HttpPut("organizations/{id}")]
    [API.Filters.Resource("organization-profiles")]
    [PermissionRequired("contacts.update")]
    [PermissionRequired("organization-profiles.update")]
    public async Task<IActionResult> UpdateOrganization(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] UpdateOrganizationRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateOrganizationCommand(
            id,
            request.LegalName,
            request.DisplayName,
            request.TaxId
        )
        {
            RowVersion = request.RowVersion,
        };
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Atomically create a Person identity. Supply a stable Idempotency-Key to replay the
    /// encrypted Contact identifier after a lost response; omitting it creates an independent identity.
    /// </summary>
    [HttpPost("people")]
    [API.Filters.Resource("person-profiles")]
    [PermissionRequired("contacts.create")]
    [PermissionRequired("person-profiles.create")]
    public async Task<IActionResult> CreatePerson(
        [FromBody] CreatePersonRequest request,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(
            new PersonCreateWireCommand(
                request.FullName,
                request.DisplayName,
                request.GivenName,
                request.MiddleNames,
                request.FamilyName,
                request.DateOfBirth,
                request.IsMinor
            ),
            ct
        );
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        var displayName = string.IsNullOrWhiteSpace(request.DisplayName)
            ? request.FullName
            : request.DisplayName;
        var encryptedId = result.Value;
        return this.ToIdempotentCreatedAtActionResult(
            result,
            nameof(GetProfile),
            new { id = encryptedId },
            new
            {
                id = encryptedId,
                type = "Person",
                displayName,
                fullName = request.FullName,
                givenName = string.IsNullOrWhiteSpace(request.GivenName) ? null : request.GivenName,
                middleNames = string.IsNullOrWhiteSpace(request.MiddleNames)
                    ? null
                    : request.MiddleNames,
                familyName = string.IsNullOrWhiteSpace(request.FamilyName)
                    ? null
                    : request.FamilyName,
            }
        );
    }

    /// <summary>Update a Person's canonical name and optional structured name components.</summary>
    [HttpPut("people/{id}")]
    [API.Filters.Resource("person-profiles")]
    [PermissionRequired("contacts.update")]
    [PermissionRequired("person-profiles.update")]
    public async Task<IActionResult> UpdatePerson(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] UpdatePersonRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdatePersonCommand(
            id,
            request.FullName,
            request.DisplayName,
            request.GivenName,
            request.MiddleNames,
            request.FamilyName,
            request.DateOfBirth,
            request.IsMinor
        )
        {
            RowVersion = request.RowVersion,
        };
        var result = await _mediator.Send(command, ct);
        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Update an existing contact
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("contacts.update")]
    public async Task<IActionResult> Update(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        [FromBody] UpdateContactRequest request,
        CancellationToken ct = default
    )
    {
        var command = new ContactUpdateWireCommand(
            id,
            request.Type,
            request.DisplayName,
            request.LinkedUserId,
            request.LinkedCustomerAccountId,
            request.RowVersion
        );
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Delete a contact (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("contacts.delete")]
    public async Task<IActionResult> Delete(
        [ModelBinder(BinderType = typeof(EncryptedGuidModelBinder))] Guid id,
        CancellationToken ct = default
    )
    {
        var command = new DeleteContactCommand(id);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }
}
