using API.Extensions;
using Asp.Versioning;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Architecture;
using CustomFields.Application.FieldVersions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// The field-version lifecycle (P-10): mint a Draft copy of a definition's live schema, then publish
/// it and deprecate the version it supersedes.
///
/// <para>
/// WHY THESE ROUTES EXIST AT ALL. <see cref="CreateFieldVersionDraftCommand"/> and
/// <see cref="PublishFieldVersionCommand"/> were written, tested, and then never routed — a search for
/// either name reached only their own files and two test files. Versioning therefore worked in code
/// and was unreachable from the product. Nothing about the handlers changed here; this controller is
/// the missing wire.
/// </para>
///
/// <para>
/// A SEPARATE CONTROLLER, in the shape <c>FieldGroupsController</c> and
/// <c>FieldVisibilityRulesController</c> established: a literal sub-segment under
/// <c>custom-fields</c> with the owning field arriving as a parameter after it. Hanging
/// <c>{id}/versions/...</c> off <c>CustomFieldsController</c> would route just as well, but the flat
/// form is the module's precedent and it keeps the version lifecycle — Super-User-only and
/// cross-tenant — visibly separate from the definition CRUD any tenant user performs.
/// </para>
///
/// <para>
/// WHAT THESE ROUTES MUST NOT UNDERMINE. Both handlers hold invariants that work only because they
/// live in the handler: one draft at a time per definition, a version number one past the HIGHEST that
/// exists rather than one past the published one, a cross-tenant read of visibility rules so a
/// platform-owned field carries every tenant's rules forward, and a publish that REFUSES when the
/// outgoing version has rules and the draft has none. That refusal is the one worth naming twice: rule
/// enforcement resolves the currently published version and loads rules by its id with no fallback, so
/// publishing a rule-less version does not fail — it silently makes every conditionally hidden field
/// unconditionally visible. These endpoints add no parameter that can relax any of it: no force flag,
/// no rule-check override, and no way to name a version other than the one draft the handler finds for
/// itself.
/// </para>
///
/// <para>
/// IDS ARE ENCRYPTED IN BOTH DIRECTIONS. Inbound, the field id is decrypted with <c>TryDecrypt</c> —
/// never <c>Decrypt</c> — so a stale bookmark or a tampered path segment is a clean 400 instead of an
/// exception surfacing as a 500. The handlers <c>TryDecrypt</c> again and refuse independently; the
/// check here is a status-code refinement at the boundary, not the guard. Outbound, every version id is
/// <see cref="IIdEncryptionService.Encrypt"/>ed, which is the entire reason the two response records at
/// the bottom of this file exist: both handler results carry raw <see cref="Guid"/> ids, and this
/// product does not put raw primary keys on the wire.
/// </para>
///
/// <para>
/// 200, NOT 201, FOR THE DRAFT. A draft is a created resource, but no GET route for a field version
/// exists anywhere in this module, so a 201 would carry a Location header resolving to nothing. The
/// body is also the point of the call: <c>rulesCopied</c> and <c>tenantsWithRules</c> are the numbers a
/// caller compares against the source version to notice a carry-forward that dropped rules. Same
/// reasoning as <c>POST custom-fields/{id}/change-type</c>, which returns its report at 200.
/// </para>
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/custom-fields/versions")]
[BelongsToModule("CustomFields")]
[API.Filters.Resource("custom-fields")]
[Authorize]
[OperationalUserOnly]
[EnableRateLimiting("per-user")]
public class FieldVersionsController : ControllerBase
{
    private readonly ISender _mediator;
    private readonly IIdEncryptionService _idEncryption;

    public FieldVersionsController(ISender mediator, IIdEncryptionService idEncryption)
    {
        _mediator = mediator;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Mint a Draft version of one custom field by cloning its currently Published version — scalars,
    /// options and visibility rules.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Refuses with 409 when a draft already exists (there is deliberately one at a time), when the
    /// field has no definition twin, or when it has no Published version to clone.
    /// </para>
    /// <para>
    /// Compare <c>rulesCopied</c> against the source version's rule count. A draft that carried zero
    /// rules forward is the exact failure the clone-at-draft-time design exists to prevent, and this
    /// number is the cheapest way for a caller to notice it happened anyway. On a platform-owned field
    /// <c>tenantsWithRules</c> should exceed one; a 1 where the source had several means a tenant
    /// filter got in the way.
    /// </para>
    /// </remarks>
    [HttpPost("{customFieldId}/draft")]
    [PermissionRequired("custom-fields.publish")]
    [ProducesResponseType(typeof(FieldVersionDraftResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateFieldVersionDraft(
        // string, never Guid: ids are encrypted on the wire throughout this module, so a Guid
        // parameter would reject every real id.
        string customFieldId,
        CancellationToken ct = default
    )
    {
        if (!IsWellFormedId(customFieldId))
        {
            return InvalidIdResult();
        }

        var result = await _mediator.Send(new CreateFieldVersionDraftCommand(customFieldId), ct);

        return result.IsSuccess ? Ok(ToResponse(result.Value)) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Publish the field's Draft version, deprecating the version it supersedes.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The superseded version becomes Deprecated, never Archived: values captured under it stay
    /// readable and its schema stays interpretable for them.
    /// </para>
    /// <para>
    /// Refuses with 409 when the outgoing version carries visibility rules and the draft carries none.
    /// There is no override — a user who genuinely wants a field with no rules deletes the rules from
    /// the published version explicitly, which is a narrower and louder action than a publish.
    /// </para>
    /// <para>
    /// <c>rulesOnPublishedVersion</c> is the number that says whether enforcement survived. Read it.
    /// </para>
    /// </remarks>
    [HttpPost("{customFieldId}/publish")]
    [PermissionRequired("custom-fields.publish")]
    [ProducesResponseType(typeof(PublishFieldVersionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> PublishFieldVersion(
        string customFieldId,
        CancellationToken ct = default
    )
    {
        if (!IsWellFormedId(customFieldId))
        {
            return InvalidIdResult();
        }

        var result = await _mediator.Send(new PublishFieldVersionCommand(customFieldId), ct);

        return result.IsSuccess ? Ok(ToResponse(result.Value)) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// Abandon the field's Draft version, freeing the field for a new one.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Closes the dead end the other two routes created between them. A draft cannot be edited —
    /// nothing writes to a non-published version — and only one may exist per field, so before this
    /// route the first draft a user created blocked every future draft of that field permanently,
    /// while the create route's own refusal told them to "publish or discard it first".
    /// </para>
    /// <para>
    /// The draft is ARCHIVED, not deleted, and its version number is not reused: the next draft mints a
    /// higher one, so a gap in the chain is the trace of a discard. Its cloned options and visibility
    /// rules are retained against the archived version and are never enforced, because rule loading
    /// resolves the Published version only.
    /// </para>
    /// <para>
    /// Refuses with 404 when there is no draft. Deliberately not idempotent-by-silence: "there was
    /// nothing to discard" and "your draft is gone" are different answers, and a user who believes
    /// they have a draft needs to be told they do not.
    /// </para>
    /// </remarks>
    [HttpPost("{customFieldId}/discard-draft")]
    [PermissionRequired("custom-fields.publish")]
    [ProducesResponseType(typeof(DiscardFieldVersionDraftResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DiscardFieldVersionDraft(
        string customFieldId,
        CancellationToken ct = default
    )
    {
        if (!IsWellFormedId(customFieldId))
        {
            return InvalidIdResult();
        }

        var result = await _mediator.Send(new DiscardFieldVersionDraftCommand(customFieldId), ct);

        return result.IsSuccess ? Ok(ToResponse(result.Value)) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// The field's version chain, newest first, with every status including Archived.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The read the lifecycle was missing. Both write routes above refuse on conditions a caller could
    /// not previously observe — "a draft already exists", "there is no draft to publish" — and this is
    /// how a client learns which of them will happen. <c>hasDraft</c> and <c>publishedVersionNumber</c>
    /// are computed with the same predicates the two handlers use, so they cannot disagree with what a
    /// subsequent call decides.
    /// </para>
    /// <para>
    /// <c>ruleCount</c> is counted across ALL tenants, the same way the publish handler counts when
    /// deciding whether to refuse. Comparing the draft's count against the published version's is how a
    /// caller predicts the rule-loss refusal before triggering it.
    /// </para>
    /// <para>
    /// Requires only <c>custom-fields.view</c>, unlike the write routes: reading a version chain
    /// discloses version numbers, statuses, dates and two counts, none of which is a schema detail or a
    /// tenant's data. The per-type configuration blob is deliberately not returned.
    /// </para>
    /// <para>
    /// Answers 200 with an empty list for a field that has no definition twin. That is an empty chain,
    /// not a missing resource — the create route refuses the same condition with a 409 because it is
    /// being asked to extend a chain, which a read is not.
    /// </para>
    /// </remarks>
    [HttpGet("{customFieldId}")]
    [PermissionRequired("custom-fields.view")]
    [ProducesResponseType(typeof(FieldVersionsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFieldVersions(
        string customFieldId,
        CancellationToken ct = default
    )
    {
        if (!IsWellFormedId(customFieldId))
        {
            return InvalidIdResult();
        }

        var result = await _mediator.Send(new GetFieldVersionsQuery(customFieldId), ct);

        // Returned as-is, with no response record of its own: unlike the two command results, this
        // handler already encrypts every id it emits, so there is nothing left for the boundary to
        // translate. A mirror record here would exist only to be copied field for field.
        return result.IsSuccess ? Ok(result.Value) : this.ErrorResult(result.Error);
    }

    /// <summary>
    /// TryDecrypt, not Decrypt, and the decrypted value is deliberately discarded: the handler
    /// decrypts the id itself and refuses on its own if this passes, so all this decides is whether a
    /// malformed path segment answers 400 (an unusable request) rather than the handler's 404 (a
    /// statement about the data).
    /// </summary>
    private bool IsWellFormedId(string customFieldId)
    {
        var id = _idEncryption.TryDecrypt(customFieldId);

        return id is not null && id != Guid.Empty;
    }

    /// <summary>
    /// 400 carrying the standard error body. <c>this.ErrorResult</c> cannot produce a 400 — its
    /// <see cref="ErrorType.Validation"/> maps to 422 — and a malformed id is not a validation failure
    /// on a submitted field, it is an unusable request line.
    /// </summary>
    private IActionResult InvalidIdResult() =>
        this.BadRequestError("The custom field id is invalid.", ErrorCodes.InvalidId);

    private FieldVersionDraftResponse ToResponse(FieldVersionDraftResult result) =>
        new(
            _idEncryption.Encrypt(result.DraftVersionId),
            result.VersionNumber,
            result.OptionsCopied,
            result.RulesCopied,
            result.TenantsWithRules
        );

    private DiscardFieldVersionDraftResponse ToResponse(DiscardFieldVersionDraftResult result) =>
        new(
            _idEncryption.Encrypt(result.DiscardedVersionId),
            result.VersionNumber,
            result.OptionsRetained,
            result.RulesRetained
        );

    private PublishFieldVersionResponse ToResponse(PublishFieldVersionResult result) =>
        new(
            _idEncryption.Encrypt(result.PublishedVersionId),
            result.VersionNumber,
            // Null stays null. There genuinely was no incumbent when a definition's first version is
            // published, and encrypting Guid.Empty would hand the caller a resolvable-looking id for a
            // version that never existed.
            result.DeprecatedVersionId
                is { } deprecated
                ? _idEncryption.Encrypt(deprecated)
                : null,
            result.RulesOnPublishedVersion
        );
}

/// <summary>
/// What a draft carried across. Mirrors <see cref="FieldVersionDraftResult"/> exactly except that the
/// version id is the ENCRYPTED string rather than the raw Guid, which is why this record exists rather
/// than the handler result being returned directly.
/// </summary>
/// <param name="DraftVersionId">Encrypted id of the new draft.</param>
/// <param name="VersionNumber">Its version number, one past the highest that existed.</param>
/// <param name="OptionsCopied">How many options were cloned.</param>
/// <param name="RulesCopied">
/// How many visibility rules were cloned. Compare against the source version: zero here where the
/// source had rules means the new version will hide nothing.
/// </param>
/// <param name="TenantsWithRules">How many distinct tenants authored the copied rules.</param>
/// <summary>
/// Represents the FieldVersionDraftResponse type.
/// </summary>
public sealed record FieldVersionDraftResponse(
    string DraftVersionId,
    int VersionNumber,
    int OptionsCopied,
    int RulesCopied,
    int TenantsWithRules
);

/// <summary>
/// The outcome of a publish. Mirrors <see cref="PublishFieldVersionResult"/> with encrypted ids, for
/// the same reason as <see cref="FieldVersionDraftResponse"/>.
/// </summary>
/// <param name="PublishedVersionId">Encrypted id of the version now live.</param>
/// <param name="VersionNumber">Its number.</param>
/// <param name="DeprecatedVersionId">
/// Encrypted id of the version it superseded, or null when there was none.
/// </param>
/// <param name="RulesOnPublishedVersion">
/// How many visibility rules the newly published version carries — whether enforcement survived.
/// </param>
/// <summary>
/// Represents the PublishFieldVersionResponse type.
/// </summary>
public sealed record PublishFieldVersionResponse(
    string PublishedVersionId,
    int VersionNumber,
    string? DeprecatedVersionId,
    int RulesOnPublishedVersion
);

/// <summary>
/// The outcome of a discard. Mirrors <see cref="DiscardFieldVersionDraftResult"/> with the version id
/// encrypted, for the same reason as the two records above.
/// </summary>
/// <param name="DiscardedVersionId">Encrypted id of the version now Archived.</param>
/// <param name="VersionNumber">
/// The number it held. Reported because it is NOT freed for reuse — the next draft mints a higher one,
/// so this is the number that will be missing from the chain.
/// </param>
/// <param name="OptionsRetained">
/// Options left attached to the archived version. Retained, not deleted, and never enforced.
/// </param>
/// <param name="RulesRetained">
/// Visibility rules left attached, counted across all tenants — a platform-owned field's draft holds
/// rules authored by tenants other than the caller, and this is what was abandoned with it.
/// </param>
/// <summary>
/// Represents the DiscardFieldVersionDraftResponse type.
/// </summary>
public sealed record DiscardFieldVersionDraftResponse(
    string DiscardedVersionId,
    int VersionNumber,
    int OptionsRetained,
    int RulesRetained
);
