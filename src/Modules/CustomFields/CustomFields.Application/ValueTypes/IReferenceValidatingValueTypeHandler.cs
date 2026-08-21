using Core.Application.Common;
using CustomFields.Domain.Entities;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 4. An OPTIONAL second validation pass for a value type whose write gate needs to hit the
/// database — implemented today only by the two reference handlers, whose gate is "may this caller
/// actually read the record they are pointing at".
///
/// <para>
/// WHY THIS IS NOT JUST PART OF <see cref="IValueTypeHandler.Validate"/>. That method is synchronous,
/// and every one of the seventeen handlers before this wave validated with pure in-process logic —
/// parsing, ranges, grammars, an option list already loaded into memory. A reference is the first value
/// type whose validity depends on another module's rows and on the caller's permissions, so the check
/// is unavoidably a <c>Task</c>. Blocking on it inside the synchronous <c>Validate</c> —
/// <c>.GetAwaiter().GetResult()</c> on a request thread — is the standard way to deadlock or starve an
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
/// seam, for exactly the same reason — the interface deliberately does not know about anything but the
/// shared scalar columns. This interface is that seam made explicit and typed, rather than a
/// <c>handler is EntityReferenceValueTypeHandler</c> concrete-class test in the command handler, which
/// would have to be extended by hand for every future type with the same need.
/// </para>
///
/// <para>
/// CONTRACT. Runs only AFTER <see cref="IValueTypeHandler.Validate"/> has succeeded, and receives that
/// method's own output, so an implementation may rely on shape and registration already holding. It
/// returns the value to persist — normally the same instance, unchanged — so that a caller composes the
/// two passes identically and cannot accidentally persist the pre-authorization value. It is NEVER
/// called for an empty value, for the same reason Validate is not: there is no target to authorize.
/// </para>
///
/// <para>
/// FAILING TO CALL THIS IS A SECURITY HOLE, not a missing feature: the sync Validate alone will happily
/// store a reference to a record the caller cannot read. Every write path that persists custom-field
/// values must run it — there is one such path today
/// (<c>SaveEntityCustomFieldValuesCommandHandler</c>), and a second one added later without this call
/// would silently reintroduce the hole.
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
    Task<Result<object?>> ValidateReferenceAsync(
        object? validatedScalar, CustomField definition, CancellationToken ct);
}
