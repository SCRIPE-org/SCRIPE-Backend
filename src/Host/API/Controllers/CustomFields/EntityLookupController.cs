using API.Extensions;
using Asp.Versioning;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Backs the record picker behind Custom Fields' EntityReference and UserReference value types: browse
/// the entity types you may point at, search one of them, and resolve a reference you already hold back
/// to a display name.
///
/// <para>
/// A SEPARATE CONTROLLER FROM <c>CustomFieldsController</c>, and not merely for file size. That one is
/// blanket-gated on <c>custom-fields.view</c> — the permission to administer field DEFINITIONS. These
/// endpoints read other modules' DATA, so the only correct gate is the target entity type's own
/// <c>{PermissionResource}.view</c>, which depends on a route parameter and therefore cannot be a
/// static <c>[PermissionRequired]</c> attribute. Hanging them off the definitions controller would put
/// them behind a permission that is both wrong and, for someone who administers custom fields but may
/// not read staff, dangerously permissive.
/// </para>
///
/// <para>
/// SO WHERE IS THE AUTHORIZATION? Entirely inside <see cref="IEntityLookupRegistry"/>, which resolves
/// the entity type, requires that type's own view permission, checks a provider is composed into this
/// host, and dispatches to the owning module's tenant- and soft-delete-filtered repository — the
/// identical sequence for both the paged and the single-record path, shared in one private method there
/// so the two cannot drift. This controller adds no authorization of its own beyond the coarse
/// <c>[Authorize]</c>/<c>[AdminOnly]</c> that every sibling carries, and deliberately duplicates none:
/// a second copy here would be a second thing to keep in step.
/// </para>
///
/// <para>
/// IDS ARE ENCRYPTED IN BOTH DIRECTIONS. Every id these endpoints emit is
/// <see cref="IIdEncryptionService.Encrypt"/>ed, and the one they accept is decrypted with
/// <c>TryDecrypt</c> — never <c>Decrypt</c>, so a stale or tampered value becomes a clean 400 rather
/// than an exception. These are other modules' primary keys; this product does not put raw primary keys
/// on the wire, and a picker is exactly the surface that would otherwise leak thousands of them at
/// once.
/// </para>
///
/// <para>
/// NOT ROUTED THROUGH THE MEDIATOR, unlike every sibling CustomFields controller, and this is the one
/// place worth flagging. <see cref="IEntityLookupRegistry"/> is already the application-layer service
/// this would delegate to: it returns <see cref="Result{T}"/>, it enforces its own authorization, and
/// it is the seam every module implements against. A command/query wrapper around three calls would add
/// six files whose entire body is a pass-through, and would put a second, thinner authorization story in
/// between the endpoint and the one that actually matters.
/// </para>
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/entity-lookup")]
[BelongsToModule("CustomFields")]
[Authorize]
[AdminOnly]
[EnableRateLimiting("per-user")]
public class EntityLookupController : ControllerBase
{
    private readonly IEntityLookupRegistry _lookup;
    private readonly IIdEncryptionService _idEncryption;

    public EntityLookupController(IEntityLookupRegistry lookup, IIdEncryptionService idEncryption)
    {
        _lookup = lookup;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// The entity types this caller may actually pick from right now — registered, backed by a live
    /// provider in this deployment, and permitted.
    ///
    /// <para>
    /// Returning the filtered set rather than the full catalog is the point: a UI that rendered every
    /// registered type would offer choices that 403 the moment they are used, and the alternative —
    /// probing each key and discarding the failures — is a fistful of denials per page load. An empty
    /// list here is a legitimate answer meaning "you may not reference anything", not an error.
    /// </para>
    /// </summary>
    [HttpGet("types")]
    [ProducesResponseType(typeof(IReadOnlyList<EntityLookupTypeResponse>), StatusCodes.Status200OK)]
    public IActionResult GetAvailableTypes()
    {
        var types = _lookup
            .GetAvailableTypes()
            .Select(t => new EntityLookupTypeResponse(
                t.Key,
                t.OwningModule,
                t.DisplayNameEn,
                t.DisplayNameAr
            ))
            .ToList();

        return Ok(types);
    }

    /// <summary>
    /// One page of selectable records of a given type — the picker's own list call.
    /// </summary>
    /// <remarks>
    /// pageSize is capped at <see cref="PagedResult{T}.MaxPageSize"/> by <c>PagedResult</c> itself, and
    /// clamped here as well so the cap is visible at the endpoint rather than only as a surprise
    /// downstream — the same belt-and-braces every sibling list endpoint in this codebase applies.
    /// </remarks>
    [HttpGet("{entityTypeKey}")]
    [ProducesResponseType(typeof(PagedResult<EntityLookupItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Search(
        string entityTypeKey,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default
    )
    {
        pageSize = Math.Min(pageSize, 100);

        var result = await _lookup.SearchAsync(
            new EntityLookupRequest(entityTypeKey, search, page, pageSize),
            ct
        );

        return result.IsSuccess ? Ok(result.Value.Map(ToResponse)) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Resolves one reference the caller already holds back to the record it points at — the read half
    /// of the feature, and the only way a stored EntityReference/UserReference ever renders as a name.
    ///
    /// <para>
    /// WHY A SEPARATE CALL RATHER THAN THE NAME TRAVELLING WITH THE VALUE. Two reasons, and the second
    /// is the binding one. A name resolved at write time and stored alongside the id would be readable
    /// by anyone holding the OWNER record's permission, while the name itself is guarded by the TARGET
    /// type's — so snapshotting is a permission bypass wearing a performance argument. And a name
    /// resolved inline on every values read would fan out one cross-module query per referencing field
    /// per row, which on the bulk values endpoint is a query per cell.
    /// </para>
    ///
    /// <para>
    /// WHAT THE FAILURE CODES TELL THE CALLER. 403 means the caller lacks the target type's view
    /// permission — their own role, not a fact about the record. 404 means the record does not resolve:
    /// deleted, soft-deleted, or another tenant's, deliberately merged into one answer so this endpoint
    /// cannot be used to test whether an id exists in a tenant the caller cannot see. Those two being
    /// distinguishable, and the three inside the 404 not being, is the exact line
    /// <see cref="IEntityLookupRegistry.ResolveAsync"/> documents and exists to hold. A UI should render
    /// them differently — "no access" versus "record deleted" — because the fixes are a role change and
    /// a data change respectively, and a single grey dash for both is what makes a dangling reference
    /// invisible for a year.
    /// </para>
    /// </summary>
    [HttpGet("{entityTypeKey}/{id}")]
    [ProducesResponseType(typeof(EntityLookupItemResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Resolve(
        string entityTypeKey,
        string id,
        CancellationToken ct = default
    )
    {
        // TryDecrypt, not Decrypt: a stale bookmark or a tampered id is a 400, never a 500.
        var entityId = _idEncryption.TryDecrypt(id);
        if (entityId is null || entityId == Guid.Empty)
        {
            return this.ErrorResult(
                Error.Validation(ErrorCodes.InvalidId, "The record id is invalid.")
            );
        }

        var result = await _lookup.ResolveAsync(entityTypeKey, entityId.Value, ct);

        return result.IsSuccess ? Ok(ToResponse(result.Value)) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// The single projection both read endpoints go through, so the paged shape and the resolved shape
    /// cannot diverge — a client that renders a picked row and a stored reference is rendering the same
    /// contract. Encrypting here rather than in the registry keeps
    /// <see cref="EntityLookupItem"/> a plain domain-facing projection for in-process callers, and puts
    /// the wire concern at the wire.
    /// </summary>
    private EntityLookupItemResponse ToResponse(EntityLookupItem item) =>
        new(_idEncryption.Encrypt(item.Id), item.DisplayName, item.Secondary, item.IsActive);
}

/// <summary>One entity type a caller may reference, for populating a "pick a record type" control.</summary>
/// <param name="Key">The stable cross-module key to send back as <c>entityTypeKey</c>.</param>
/// <param name="OwningModule">Which module owns it — lets a UI group the list.</param>
/// <param name="DisplayNameEn">English label.</param>
/// <param name="DisplayNameAr">Arabic label.</param>
/// <summary>
/// Represents the EntityLookupTypeResponse type.
/// </summary>
public sealed record EntityLookupTypeResponse(
    string Key,
    string OwningModule,
    string DisplayNameEn,
    string DisplayNameAr
);

/// <summary>
/// One selectable or resolved record. Mirrors <see cref="EntityLookupItem"/> exactly except that the id
/// is the ENCRYPTED string, never the raw Guid — which is the entire reason this response type exists
/// rather than the projection being returned directly.
/// </summary>
/// <param name="Id">Encrypted record id. Send this back verbatim as the reference value's <c>entityId</c>.</param>
/// <param name="DisplayName">Primary label. Never blank.</param>
/// <param name="Secondary">Optional disambiguator; null when the owning module judged that any such field would be PII the picker does not need.</param>
/// <param name="IsActive">False for a row that still exists and is still selectable but is dormant. Never means deleted — a deleted row does not resolve at all.</param>
/// <summary>
/// Represents the EntityLookupItemResponse type.
/// </summary>
public sealed record EntityLookupItemResponse(
    string Id,
    string DisplayName,
    string? Secondary,
    bool IsActive
);
