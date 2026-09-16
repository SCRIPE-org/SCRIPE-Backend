using Core.Application.Common;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 4 follow-up. An OPTIONAL capability for a value type whose values point at a record in
/// ANOTHER entity type, and which can therefore be PINNED at definition time to exactly which entity
/// type it points at — "this field holds an Employee", not merely "this field holds a reference".
/// Implemented today by <see cref="EntityReferenceValueTypeHandler"/> and, inheriting it,
/// <see cref="UserReferenceValueTypeHandler"/>.
///
/// <para>
/// WHY A SEPARATE INTERFACE RATHER THAN A FLAG ON <see cref="ValueTypeDescriptor"/>. Descriptor is a
/// field-for-field mirror of SCRIPE-Frontend's own <c>ValueTypeCatalogEntry</c> — its doc comment says
/// so, and every member on it exists because that catalog needs it. Adding a backend-only member would
/// break the one property that makes Descriptor trustworthy. More importantly the pin is not a
/// boolean: it needs the registry to resolve a key and the handler's own code-owned target allowlist to
/// approve it, both of which live on the handler and neither of which a presentation record can carry.
/// </para>
///
/// <para>
/// WHY NOT REUSE <see cref="IReferenceValidatingValueTypeHandler"/>, which today happens to be
/// implemented by exactly the same two classes. That interface means "this type's write gate needs a
/// database round trip"; this one means "this type points at another entity type". They coincide now
/// and are not the same claim — a future type could need an async gate without targeting anything
/// (a uniqueness check across the tenant, say), and collapsing the two would silently hand it a
/// definition-level target-type field it has no use for. The module's own precedent is to keep one
/// interface per capability and test the capability, never the concrete class (ruling R9.5).
/// </para>
///
/// <para>
/// CALLERS GO THROUGH <see cref="ReferenceTargetOwnership"/>, not through this interface directly —
/// the same relationship <see cref="SelectOptionsOwnership"/> has to
/// <see cref="ValueTypeDescriptor.HasOptions"/>. That helper owns the one refusal this interface
/// cannot express (a target key submitted for a value type that targets nothing at all) and is the
/// single place every call site shares, so a future targeted type is picked up with no edit anywhere.
/// </para>
/// </summary>
public interface IEntityTargetedValueTypeHandler
{
    /// <summary>
    /// DEFINITION-TIME gate. Validates a submitted target entity-type key against the registry and
    /// this type's own allowlist, and returns the value to PERSIST on success — the registry's own
    /// canonical casing, so a definition never stores whatever casing the admin's client happened to
    /// send, exactly as <c>EntityReferenceValueTypeHandler.Validate</c> already does for a value's key.
    ///
    /// <para>
    /// A null/blank submission is SUCCESS with a null result, never a refusal: leaving a reference
    /// field unpinned is legal and is what every reference field created before this capability
    /// existed already is. See <c>CustomField.ReferenceTargetEntityTypeKey</c> for why that has to
    /// stay legal rather than being tightened later.
    /// </para>
    /// </summary>
    Result<string?> NormalizeTargetEntityTypeKey(string? submittedTargetEntityTypeKey);

    /// <summary>
    /// READ-TIME projection: the entity-type key a picker should offer for a field configured this
    /// way, or null when it genuinely cannot be known and the client must keep asking per value.
    ///
    /// <para>
    /// NOT simply the stored key echoed back. It resolves through the registry (so the caller gets
    /// canonical casing even for a row written before this capability normalized on write), and it
    /// lets a type whose target set is statically known answer even when UNPINNED —
    /// <see cref="UserReferenceValueTypeHandler"/> has exactly one legal target, so a picker for it can
    /// be built today with no definition-level configuration at all, which is what that class's own doc
    /// comment already claimed and nothing had yet surfaced.
    /// </para>
    /// </summary>
    string? ResolveTargetEntityTypeKey(string? configuredTargetEntityTypeKey);
}
