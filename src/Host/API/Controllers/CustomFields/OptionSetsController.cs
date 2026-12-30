using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Authorization;
using Core.Infrastructure.Architecture;
using CustomFields.Application.OptionSets;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// Shared option-set endpoints (P-4) -- reusable, versioned option lists that many Select and
/// MultiSelect fields can bind to instead of each owning a private copy of the same twenty labels.
///
/// <para>
/// Same authorization shape as <c>FieldGroupsController</c>: <c>[Authorize]</c> and
/// <c>[OperationalUserOnly]</c> gate the controller, and each action carries its own permission on the
/// <c>custom-field-option-sets</c> resource. Binding is a permission of its own rather than a reuse
/// of "update", because rebinding a field can deactivate options that field is currently offering,
/// which is a different blast radius from renaming a set.
/// </para>
///
/// <para>
/// Every guard these endpoints depend on is re-checked in the handlers -- ownership, system-managed,
/// stable-key uniqueness and the bind collision refusal are all server-side and none of them trusts a
/// value from the request.
/// </para>
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/custom-fields/option-sets")]
[BelongsToModule("CustomFields")]
[API.Filters.Resource("custom-field-option-sets")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class OptionSetsController : ControllerBase
{
    private readonly ISender _mediator;

    public OptionSetsController(ISender mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// List every option set visible to the caller -- their own tenant's plus every platform-owned
    /// one.
    /// </summary>
    [HttpGet]
    [PermissionRequired("custom-field-option-sets.view")]
    [ProducesResponseType(typeof(IReadOnlyList<OptionSetResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOptionSets(CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetOptionSetsQuery(), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>One set with its whole version chain.</summary>
    [HttpGet("{id}")]
    [PermissionRequired("custom-field-option-sets.view")]
    [ProducesResponseType(typeof(OptionSetDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOptionSet(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new GetOptionSetByIdQuery(id), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>One version with its full item list -- what a bind decision is made against.</summary>
    [HttpGet("versions/{versionId}")]
    [PermissionRequired("custom-field-option-sets.view")]
    [ProducesResponseType(typeof(OptionSetVersionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOptionSetVersion(
        string versionId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new GetOptionSetVersionQuery(versionId), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>Create a set. It has no versions yet, so nothing can bind to it until one is published.</summary>
    [HttpPost]
    [PermissionRequired("custom-field-option-sets.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CreateOptionSet(
        [FromBody] CreateOptionSetRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateOptionSetCommand(
            request.StableKey,
            request.LabelEn,
            request.LabelAr,
            request.Description,
            request.IsGlobal
        );

        var result = await _mediator.Send(command, ct);

        return result.IsSuccess
            ? Created(
                $"/api/v1/custom-fields/option-sets/{result.Value}",
                new { id = result.Value }
            )
            : this.ErrorResult(result.Error);
    }

    /// <summary>Update a set's display metadata. Refused outright for a platform-maintained set.</summary>
    [HttpPut("{id}")]
    [PermissionRequired("custom-field-option-sets.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateOptionSet(
        string id,
        [FromBody] UpdateOptionSetRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateOptionSetCommand(
            id,
            request.LabelEn,
            request.LabelAr,
            request.Description
        );
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Delete a set (soft delete). Refused while any field, in any tenant, is still bound to one of
    /// its versions.
    /// </summary>
    [HttpDelete("{id}")]
    [PermissionRequired("custom-field-option-sets.delete")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteOptionSet(string id, CancellationToken ct = default)
    {
        var result = await _mediator.Send(new DeleteOptionSetCommand(id), ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>Add the next Draft version to a set, with its full item list.</summary>
    [HttpPost("{id}/versions")]
    [PermissionRequired("custom-field-option-sets.create")]
    [ProducesResponseType(typeof(object), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> CreateOptionSetVersion(
        string id,
        [FromBody] OptionSetVersionItemsRequest request,
        CancellationToken ct = default
    )
    {
        var command = new CreateOptionSetVersionCommand(id, MapItems(request));
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess
            ? Created(
                $"/api/v1/custom-fields/option-sets/versions/{result.Value}",
                new { id = result.Value }
            )
            : this.ErrorResult(result.Error);
    }

    /// <summary>Replace a DRAFT version's item list. Refused for any other status.</summary>
    [HttpPut("versions/{versionId}")]
    [PermissionRequired("custom-field-option-sets.update")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateOptionSetVersion(
        string versionId,
        [FromBody] OptionSetVersionItemsRequest request,
        CancellationToken ct = default
    )
    {
        var command = new UpdateOptionSetVersionCommand(versionId, MapItems(request));
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Publish a Draft version, demoting whatever was Published before it. Fields already bound to an
    /// earlier version are NOT moved -- they stay pinned until a user rebinds them.
    /// </summary>
    [HttpPost("versions/{versionId}/publish")]
    [PermissionRequired("custom-field-option-sets.publish")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> PublishOptionSetVersion(
        string versionId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new PublishOptionSetVersionCommand(versionId), ct);

        return result.IsSuccess ? NoContent() : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Bind a field version to a published option-set version for the first time.
    ///
    /// <para>
    /// Refuses with the offending keys named if any hand-authored option on that field shares a key
    /// with an incoming set item -- a materialised option takes its key verbatim from the item, so the
    /// user has to rename their own option first.
    /// </para>
    /// </summary>
    [HttpPost("bindings/{fieldVersionId}")]
    [PermissionRequired("custom-field-option-sets.bind")]
    [ProducesResponseType(typeof(OptionSetBindingResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> BindOptionSet(
        string fieldVersionId,
        [FromBody] BindOptionSetRequest request,
        CancellationToken ct = default
    )
    {
        var command = new BindOptionSetCommand(fieldVersionId, request.OptionSetVersionId);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Move an already-bound field version to a different published option-set version. The only way
    /// a field ever follows a set's newer item list.
    /// </summary>
    [HttpPut("bindings/{fieldVersionId}")]
    [PermissionRequired("custom-field-option-sets.bind")]
    [ProducesResponseType(typeof(OptionSetBindingResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RebindOptionSet(
        string fieldVersionId,
        [FromBody] BindOptionSetRequest request,
        CancellationToken ct = default
    )
    {
        var command = new RebindOptionSetCommand(fieldVersionId, request.OptionSetVersionId);
        var result = await _mediator.Send(command, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Stop a field version following a shared set. Clears the binding and leaves every option row
    /// exactly as it is.
    /// </summary>
    [HttpDelete("bindings/{fieldVersionId}")]
    [PermissionRequired("custom-field-option-sets.bind")]
    [ProducesResponseType(typeof(OptionSetBindingResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UnbindOptionSet(
        string fieldVersionId,
        CancellationToken ct = default
    )
    {
        var result = await _mediator.Send(new UnbindOptionSetCommand(fieldVersionId), ct);

        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Request items to command items. Positional, and the reason it is a named method rather than an
    /// inline lambda in two places is that a mapping like this one has already silently dropped a
    /// parameter in this module once.
    /// </summary>
    private static List<OptionSetItemInput> MapItems(OptionSetVersionItemsRequest request) =>
        request
            .Items.Select(i => new OptionSetItemInput(
                i.Key,
                i.LabelEn,
                i.LabelAr,
                i.Color,
                i.IconKey,
                i.SortOrder,
                i.Status
            ))
            .ToList();
}
