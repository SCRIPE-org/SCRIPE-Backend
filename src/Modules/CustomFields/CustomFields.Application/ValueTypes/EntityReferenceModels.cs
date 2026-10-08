using Core.Application.Abstractions;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// The parsed-but-not-yet-validated payload for an entity reference value: the target entity-type key
/// and the encrypted target id, both exactly as submitted and neither validated until
/// <see cref="EntityReferenceValueTypeHandler.Validate"/> runs. Mirrors
/// <see cref="CurrencyInput"/>'s shape and role for its own two-piece value.
/// </summary>
/// <param name="EntityTypeKey">Target entity-type key as submitted; not yet checked against the registry.</param>
/// <param name="EncryptedEntityId">
/// Target id as submitted â€” the opaque string <see cref="IIdEncryptionService.Encrypt"/> produced.
/// Deliberately still encrypted at this stage: decryption is a validation step with its own refusal
/// message, not a parsing step.
/// </param>
/// <summary>
/// Represents the EntityReferenceInput type.
/// </summary>
public sealed record EntityReferenceInput(string? EntityTypeKey, string? EncryptedEntityId);

/// <summary>
/// A validated entity reference: a registered, policy-approved entity-type key in the registry's own
/// canonical casing, plus the decrypted target id. This is what
/// <see cref="EntityReferenceValueTypeHandler.Write"/> persists, and both pieces are always populated
/// together â€” unlike <see cref="CurrencyValue"/>, neither is typed nullable here, because unlike
/// Project's reassembly of a currency pair there is no read path that reuses this shape to hand back
/// whatever the columns happen to contain. <see cref="EntityReferenceProjection"/> is that shape.
/// </summary>
public sealed record EntityReferenceValue(string EntityTypeKey, Guid EntityId);

/// <summary>
/// What a read hands back for a reference value: the target's entity-type key and its id
/// re-encrypted for the wire. No display name, on purpose â€” see
/// <see cref="EntityReferenceValueTypeHandler.Project"/>. A client renders this by calling the entity
/// lookup's resolve endpoint, which re-applies the target type's own read permission and reports,
/// distinguishably, whether the target resolved, is gone, or is not the caller's to read.
/// </summary>
/// <param name="EntityTypeKey">The target's registered entity-type key, canonical casing.</param>
/// <param name="EntityId">The target's id, encrypted â€” never the raw Guid.</param>
/// <summary>
/// Represents the EntityReferenceProjection type.
/// </summary>
public sealed record EntityReferenceProjection(string EntityTypeKey, string EntityId);
