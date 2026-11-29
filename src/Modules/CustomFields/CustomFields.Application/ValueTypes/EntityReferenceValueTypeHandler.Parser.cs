using System.Text.Json;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Represents the EntityReferenceValueTypeHandler type.
/// </summary>
public partial class EntityReferenceValueTypeHandler
{
    /// <summary>
    /// Wire shape: <c>{ "entityTypeKey": "hrms.staff-member", "entityId": "&lt;encrypted&gt;" }</c>.
    ///
    /// <para>
    /// Does NOT delegate to <see cref="ValueTypeParsing.ExtractScalar"/>, for the same reason
    /// <see cref="CurrencyValueTypeHandler.Parse"/> and <see cref="DateTimeValueTypeHandler.Parse"/>
    /// do not: that helper fails closed on <c>JsonValueKind.Object</c> by design, and a two-piece value
    /// has no single-scalar wire shape to extract in the first place. Both property names are reused
    /// from concepts this codebase already names — <c>entityTypeKey</c> is what
    /// <see cref="EntityLookupRequest"/> and every values endpoint's route already call it — rather
    /// than invented here, the same convention DateTime's "timeZoneId" and Currency's "currencyCode"
    /// followed.
    /// </para>
    ///
    /// <para>
    /// THE ID ON THE WIRE IS ENCRYPTED, in both directions, because it is another module's primary
    /// key and this product does not put raw primary keys on the wire. It arrives as the opaque string
    /// <see cref="IIdEncryptionService.Encrypt"/> produced and is decrypted in <see cref="Validate"/>,
    /// not here: a value that fails to decrypt is a validation failure with a localized message, not an
    /// unparseable payload, and conflating the two would report "malformed request" for what is really
    /// a stale or tampered id. A non-string <c>entityId</c> DOES fail here, closed, because no JSON
    /// number or object can ever be an encrypted id — the same fail-closed posture Currency takes on a
    /// non-string currencyCode.
    /// </para>
    ///
    /// <para>
    /// Direct CLR construction (tests, in-process callers) is accepted as an
    /// <see cref="EntityReferenceInput"/> passed straight through, the same convention every other
    /// two-piece handler's Parse already documents.
    /// </para>
    /// </summary>
    public (object? Scalar, bool WasExtractable) Parse(object? raw)
    {
        if (raw is null)
        {
            return (null, true);
        }

        if (raw is EntityReferenceInput direct)
        {
            return (direct, true);
        }

        if (raw is not JsonElement element)
        {
            // Some other CLR shape entirely (a bare string or number, the way a scalar type would
            // receive it). A reference has no single-scalar wire shape, so this can never be valid.
            return (null, false);
        }

        if (element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return (null, true);
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            return (null, false);
        }

        if (
            !TryReadStringProperty(element, "entityTypeKey", out var entityTypeKey)
            || !TryReadStringProperty(element, "entityId", out var encryptedId)
        )
        {
            return (null, false);
        }

        return (new EntityReferenceInput(entityTypeKey, encryptedId), true);
    }

    /// <summary>
    /// Reads one optional string property. Absent, null and JSON-null all yield null with success —
    /// a half-blank submission is <see cref="Validate"/>'s business, not Parse's. Any other JSON kind
    /// (number, bool, array, object) fails the WHOLE payload closed rather than being coerced into a
    /// string that would then be rejected late with a misleading message.
    /// </summary>
    private static bool TryReadStringProperty(JsonElement element, string name, out string? value)
    {
        value = null;

        if (
            !element.TryGetProperty(name, out var property)
            || property.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
        )
        {
            return true;
        }

        if (property.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = property.GetString();
        return true;
    }

    /// <summary>
    /// "Empty" means BOTH pieces are missing — mirroring
    /// <see cref="CurrencyValueTypeHandler.IsEmpty"/>'s ruling for its own two-piece value exactly,
    /// and for the same reason: this module never calls Validate when IsEmpty is true, so treating a
    /// half-blank submission as empty would let a genuinely-entered but incomplete reference through
    /// with no error at all.
    /// </summary>
    public bool IsEmpty(object? scalar)
    {
        if (scalar is null)
        {
            return true;
        }

        if (scalar is not EntityReferenceInput input)
        {
            // Parse returns no other non-null shape. Treated defensively as NOT empty, so Validate
            // gets to reject an unrecognized shape explicitly instead of this method waving it
            // through as "nothing to save".
            return false;
        }

        return string.IsNullOrWhiteSpace(input.EntityTypeKey)
            && string.IsNullOrWhiteSpace(input.EncryptedEntityId);
    }
}
