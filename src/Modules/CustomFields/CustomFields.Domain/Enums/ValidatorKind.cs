namespace CustomFields.Domain.Enums;

/// <summary>
/// A closed, developer-curated set of value validators a Text custom field may
/// opt into (Wave 2 Step 2.5, ruling D3/D6). Tenants compose an existing member
/// on a field definition; they never author a pattern themselves -- there is no
/// tenant-raw-regex path anywhere in this module, by design (design doc S-1).
/// 7 members are fixed/non-parameterized, needing only <c>CustomField.ValidatorKind</c>
/// itself: <see cref="Iban"/>, <see cref="EgyptianNationalId"/>,
/// <see cref="SaudiNationalId"/>, <see cref="EmiratiNationalId"/>, <see cref="Imei"/>,
/// <see cref="SwiftBic"/>, <see cref="VehiclePlate"/>.
/// 6 members are parameterized via <c>CustomField.ValidatorParam</c>:
/// <see cref="PostalCode"/>, <see cref="NumericRange"/>, <see cref="LengthRange"/>,
/// <see cref="OneOfList"/>, <see cref="WildcardContains"/>, <see cref="WildcardStartsWith"/>.
/// Member values are persisted as integers on CustomField.ValidatorKind
/// (no HasConversion&lt;string&gt;() -- house pattern is int, matching ValueType).
/// They must NEVER be renumbered, reordered, or reused once shipped.
/// </summary>
public enum ValidatorKind
{
    Iban = 0,
    EgyptianNationalId = 1,
    SaudiNationalId = 2,
    EmiratiNationalId = 3,
    Imei = 4,
    SwiftBic = 5,
    VehiclePlate = 6,
    PostalCode = 7,
    NumericRange = 8,
    LengthRange = 9,
    OneOfList = 10,
    WildcardContains = 11,
    WildcardStartsWith = 12,
}
