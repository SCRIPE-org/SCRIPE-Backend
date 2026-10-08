using Core.Application.Common;
using CustomFields.Domain.Entities;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 4. An OPTIONAL second validation pass for a value type whose write gate needs to hit the
/// database â€” implemented today only by the two reference handlers, whose gate is "may this caller
/// actually read the record they are pointing at".
///
/// <para>
/// WHY THIS IS NOT JUST PART OF <see cref="IValueTypeHandler.Validate"/>. That method is synchronous,
/// and every one of the seventeen handlers before this wave validated with pure in-process logic â€”
/// parsing, ranges, grammars, an option list already loaded into memory. A reference is the first value
/// type whose validity depends on another module's rows and on the caller's permissions, so the check
/// is unavoidably a <c>Task</c>. Blocking on it inside the synchronous <c>Validate</c> â€”
/// <c>.GetAwaiter().GetResult()</c> on a request thread â€” is the standard way to deadlock or starve an
/// ASP.NET Core thread pool, and this is a check that runs inside a loop over every field on the
/// record. Widening <c>IValueTypeHandler.Validate</c> to async instead would force all seventeen
/// existing handlers, and every one of their test files, to become async for a capability none of them
/// has any use for.
/// </para>
///
/// <para>
/// So this follows the module's own precedent for a write-side concern that a handler cannot express
/// through the shared column bundle: ruling R9.2 already put Select's <c>ValueOptionId</c> resolution
/// and MultiSelect's child-row writes OUTSIDE <c>IValueTypeHandler</c>, in the command handler's own
/// seam, for exactly the same reason â€” the interface deliberately does not know about anything but the
/// shared scalar columns. This interface is that seam made explicit and typed, rather than a
/// <c>handler is EntityReferenceValueTypeHandler</c> concrete-class test in the command handler, which
/// would have to be extended by hand for every future type with the same need.
/// </para>
///
/// <para>
/// CONTRACT. Runs only AFTER <see cref="IValueTypeHandler.Validate"/> has succeeded, and receives that
/// method's own output, so an implementation may rely on shape and registration already holding. It
/// returns the value to persist â€” normally the same instance, unchanged â€” so that a caller composes the
/// two passes identically and cannot accidentally persist the pre-authorization value. It is NEVER
/// called for an empty value, for the same reason Validate is not: there is no target to authorize.
/// </para>
///
/// <para>
/// FAILING TO CALL THIS IS A SECURITY HOLE, not a missing feature: the sync Validate alone will happily
/// store a reference to a record the caller cannot read. Every write path that persists custom-field
/// values must run it â€” there is one such path today
/// (<c>SaveEntityCustomFieldValuesCommandHandler</c>), and a second one added later without this call
/// would silently reintroduce the hole.
/// </para>
///
/// <para>
/// AND SINCE WAVE 3.4 THAT PARAGRAPH UNDERSTATES IT. For the two media reference types (File, Image)
/// this method is not only the read gate but the TENANT fence. <c>MediaFile.TenantId</c> is nullable
/// and the ambient tenant filter is <c>TenantId == null || TenantId == CurrentTenantId</c>, so a
/// tenant-global media row is visible through that filter to every tenant; the only thing that ties a
/// media value to the caller's own tenant is the owner-pair check those handlers add HERE. A write
/// path that skips this call therefore does not merely store an unreadable reference â€” it stores a
/// cross-tenant one. See <see cref="FileValueTypeHandler"/> for the full argument.
/// </para>
///
/// <para>
/// WHY THE OWNING RECORD IS PASSED IN. The first two implementations judged a target in the absolute:
/// "may this caller read that row". A media reference cannot be judged that way â€” the question is
/// whether the file belongs to THIS record â€” so the gate needs to know which record is being written.
/// It is passed rather than re-derived because only the caller has it: an implementation sees the
/// value and its definition, and a definition is shared by every record of its entity type.
/// </para>
/// </summary>
public interface IReferenceValidatingValueTypeHandler
{
    /// <summary>
    /// The asynchronous, database-backed half of this type's write gate. Returns the value to persist
    /// on success, or the <see cref="Error"/> that refuses the write.
    /// </summary>
    /// <param name="validatedScalar">The successful output of <see cref="IValueTypeHandler.Validate"/>.</param>
    /// <param name="definition">The owning definition, for the refusal message's field key.</param>
    /// <param name="owner">
    /// The record whose values are being written â€” see <see cref="ReferenceOwnerContext"/>. Passed to
    /// every implementation, including the ones that ignore it, so that the single call site cannot
    /// supply it to some and not others.
    /// </param>
    Task<Result<object?>> ValidateReferenceAsync(
        object? validatedScalar,
        CustomField definition,
        ReferenceOwnerContext owner,
        CancellationToken ct);
}

/// <summary>
/// Wave 3.4. The record whose custom-field values are being written â€” the OWNER of the value, never
/// the target it points at. (Those two are easy to confuse here: the value's own columns carry the
/// TARGET's type key, while this carries the owner's, which is the same distinction the
/// <c>Target</c> infix on <c>ValueTargetEntityTypeKey</c> exists to keep visible.)
///
/// <para>
/// It exists so a reference type can constrain its target RELATIVE to the record being edited instead
/// of in the absolute. <see cref="FileValueTypeHandler"/> and <see cref="ImageValueTypeHandler"/>
/// require the media file they name to be owned by exactly this record; the two Wave 4 reference
/// types have no such rule and ignore it.
/// </para>
///
/// <para>
/// A RECORD RATHER THAN TWO TRAILING PARAMETERS, for the same reason <c>MediaFileOwner</c> is one in
/// <c>IMediaFileRegistrar</c>: two trailing values of shape <c>(string, Guid)</c> could be passed
/// half-populated, or swapped with any other key/id pair in scope, and neither the compiler nor the
/// call site would flag it. This type cannot be constructed half-populated, and it names what it is
/// at the call site.
/// </para>
/// </summary>
/// <param name="EntityTypeKey">
/// The owner's entity-type key in the REGISTRY's canonical casing â€” what
/// <c>IEntityTypeRegistry.Get</c> returned, not the raw string from the request. An owner-pair
/// comparison against un-normalised client casing is how such a check starts failing silently for
/// callers who spell a key differently, which is why the canonical form is the caller's job and is
/// stated here rather than assumed.
/// </param>
/// <param name="EntityId">The owner record's own id, already decrypted.</param>
/// <summary>
/// Represents the ReferenceOwnerContext type.
/// </summary>
public sealed record ReferenceOwnerContext(string EntityTypeKey, Guid EntityId);
