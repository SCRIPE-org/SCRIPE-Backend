using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Contacts.Application.Commands;
using Contacts.Application.DTOs;
using Contacts.Application.Queries;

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
    private const int MaxEncryptedReferenceLength = 128;
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IPermissionCatalogCache? _permissionCatalog;

    public ContactsController(
        ISender mediator,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IFeatureChecker? featureChecker = null,
        IPermissionCatalogCache? permissionCatalog = null
    )
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _featureChecker = featureChecker;
        _permissionCatalog = permissionCatalog;
    }

    /// <summary>
    /// Get paginated list of parties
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
        // P5.3: Cap pageSize to prevent abuse
        pageSize = Math.Min(pageSize, 100);

        var query = new GetContactsQuery(page, pageSize, search, type, sortBy);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Index one bounded batch of existing Contact names for shared entity lookup. Platform-operator
    /// authorization is enforced by the command handler; repeat until complete is true.
    /// </summary>
    [HttpPost("search-index/backfill")]
    [AdminOnly]
    public async Task<IActionResult> BackfillSearchIndex(
        [FromQuery] int batchSize = 200,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new BackfillPartyLookupSearchTermsCommand(batchSize), ct);
        return result.IsSuccess
            ? Ok(new { updated = result.Value, complete = result.Value == 0 })
            : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get party by ID
    /// </summary>
    [HttpGet("{id}")]
    [PermissionRequired("contacts.view")]
    public async Task<IActionResult> GetById(string id, CancellationToken ct = default)
    {
        if (!TryDecryptRouteId(id, out var entityId))
        {
            return this.ErrorResult(Error.NotFound(ErrorCodes.InvalidId, "Contact ID is invalid."));
        }

        var query = new GetContactByIdQuery(entityId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Get a tenant-scoped Contact with its safe typed profile projection.
    /// </summary>
    [HttpGet("{id}/profile")]
    [PermissionRequired("contacts.view")]
    public async Task<IActionResult> GetProfile(string id, CancellationToken ct = default)
    {
        if (!TryDecryptRouteId(id, out var entityId))
        {
            return this.ErrorResult(Error.NotFound(ErrorCodes.InvalidId, "Contact ID is invalid."));
        }

        var result = await _mediator.Send(new GetPartyProfileByIdQuery(entityId), ct);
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
        pageSize = Math.Min(pageSize, 100);
        var result = await _mediator.Send(
            new GetPartyContactLookupQuery(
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
        pageSize = Math.Min(pageSize, 100);
        var result = await _mediator.Send(
            new GetPartyContactLookupQuery(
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
        var result = await _mediator.Send(new GetPartyIdentityAuditQuery(), ct);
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
            new CreateOrganizationCommand(request.LegalName, displayName, TaxId: request.TaxId),
            ct
        );
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        var encryptedId = _idEncryption.Encrypt(result.Value);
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
        string id,
        [FromBody] UpdateOrganizationRequest request,
        CancellationToken ct = default
    )
    {
        if (!TryDecryptRouteId(id, out var contactId))
        {
            return this.ErrorResult(Error.NotFound(ErrorCodes.InvalidId, "Contact ID is invalid."));
        }

        var command = new UpdateOrganizationCommand(
            contactId,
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
        var command = new CreatePersonCommand(
            request.FullName,
            request.DisplayName,
            request.GivenName,
            request.MiddleNames,
            request.FamilyName,
            null,
            null,
            null,
            request.DateOfBirth,
            request.IsMinor
        );
        var result = await _mediator.Send(command, ct);
        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        var displayName = string.IsNullOrWhiteSpace(request.DisplayName)
            ? request.FullName
            : request.DisplayName;
        var encryptedId = _idEncryption.Encrypt(result.Value);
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
        string id,
        [FromBody] UpdatePersonRequest request,
        CancellationToken ct = default
    )
    {
        if (!TryDecryptRouteId(id, out var contactId))
        {
            return this.ErrorResult(Error.NotFound(ErrorCodes.InvalidId, "Contact ID is invalid."));
        }

        var command = new UpdatePersonCommand(
            contactId,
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
    /// Compatibility adapter for the legacy create contract. New clients should use the typed
    /// Person or Organization routes; successful legacy requests are still persisted atomically
    /// with exactly one matching subtype.
    /// </summary>
    [HttpPost]
    [PermissionRequired("contacts.create")]
    public async Task<IActionResult> Create(
        [FromBody] CreateContactRequest request,
        CancellationToken ct = default
    )
    {
        // Keep this route available for external compatibility while making its status explicit.
        // ASP.NET request metrics already record the POST route and result for a measured cutover.
        Response.Headers["Deprecation"] = "true";

        if (
            request.Type
            is not (
                global::Contacts.Domain.Enums.ContactType.Person
                or global::Contacts.Domain.Enums.ContactType.Organization
            )
        )
        {
            return this.ErrorResult(
                Error.Validation(ErrorCodes.ValidationFailed, "A supported Contact type is required.")
            );
        }

        var contactType = request.Type.Value;
        var createPermission =
            contactType == global::Contacts.Domain.Enums.ContactType.Person
                ? "person-profiles.create"
                : "organization-profiles.create";

        if (
            _featureChecker is not null
            && _permissionCatalog is not null
            && _currentUser.EffectiveTenantId is { } effectiveTenantId
            && effectiveTenantId != Guid.Empty
            && !await _permissionCatalog.IsPermissionFeatureEnabledAsync(
                createPermission,
                _featureChecker,
                effectiveTenantId,
                ct
            )
        )
        {
            return Forbid();
        }

        if (!_currentUser.HasPermission(createPermission))
        {
            return Forbid();
        }

        if (!TryDecryptOptionalId(request.LinkedUserId, out var linkedUserId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Linked Admin ID is invalid.")
            );
        }

        if (!TryDecryptOptionalId(request.LinkedCustomerAccountId, out var linkedCustomerAccountId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Linked User ID is invalid.")
            );
        }

        var command = new CreateContactCommand(
            contactType,
            request.DisplayName,
            linkedUserId,
            linkedCustomerAccountId
        );
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        var encryptedId = _idEncryption.Encrypt(result.Value);
        return this.ToIdempotentCreatedAtActionResult(
            result,
            nameof(GetById),
            new { id = encryptedId },
            new { id = encryptedId }
        );
    }

    /// <summary>
    /// Update an existing party
    /// </summary>
    [HttpPut("{id}")]
    [PermissionRequired("contacts.update")]
    public async Task<IActionResult> Update(
        string id,
        [FromBody] UpdateContactRequest request,
        CancellationToken ct = default
    )
    {
        if (!TryDecryptRouteId(id, out var entityId))
        {
            return this.ErrorResult(Error.NotFound(ErrorCodes.InvalidId, "Contact ID is invalid."));
        }

        if (!TryDecryptOptionalId(request.LinkedUserId, out var linkedUserId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Linked Admin ID is invalid.")
            );
        }

        if (!TryDecryptOptionalId(request.LinkedCustomerAccountId, out var linkedCustomerAccountId))
        {
            return this.ErrorResult(
                Error.NotFound(ErrorCodes.InvalidId, "Linked User ID is invalid.")
            );
        }

        var command = new UpdateContactCommand(
            entityId,
            request.Type,
            request.DisplayName,
            linkedUserId,
            linkedCustomerAccountId
        )
        {
            RowVersion = request.RowVersion,
        };
        var result = await _mediator.Send(command, ct);

        if (!result.IsSuccess)
        {
            return this.ErrorResult(result.Error);
        }

        return NoContent();
    }

    /// <summary>
    /// Delete a party (soft delete)
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("contacts.delete")]
    public async Task<IActionResult> Delete(string id, CancellationToken ct = default)
    {
        if (!TryDecryptRouteId(id, out var entityId))
        {
            return this.ErrorResult(Error.NotFound(ErrorCodes.InvalidId, "Contact ID is invalid."));
        }

        var command = new DeleteContactCommand(entityId);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    private bool TryDecryptRouteId(string? token, out Guid id)
    {
        var decrypted =
            string.IsNullOrWhiteSpace(token) || token.Length > 128
                ? null
                : _idEncryption.TryDecrypt(token);
        id = decrypted.GetValueOrDefault();
        return decrypted.HasValue && id != Guid.Empty;
    }

    private bool TryDecryptOptionalId(string? token, out Guid? id)
    {
        if (token is null)
        {
            id = null;
            return true;
        }

        var decrypted =
            string.IsNullOrWhiteSpace(token) || token.Length > MaxEncryptedReferenceLength
                ? null
                : _idEncryption.TryDecrypt(token);
        if (decrypted.HasValue && decrypted.Value != Guid.Empty)
        {
            id = decrypted.Value;
            return true;
        }

        id = null;
        return false;
    }
}
