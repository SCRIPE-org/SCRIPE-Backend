using System.Text.Json;
using Core.Application.Abstractions.CanonicalContracts;
using Core.Application.Search;

namespace Core.Application.Tests.CanonicalContracts;

public sealed class CanonicalContractMappingAndQuarantineTests
{
    private static readonly Guid TenantA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TenantB = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid EntityOne = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid EntityTwo = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly DateTime FixedUtcNow = new(2026, 12, 31, 10, 0, 0, DateTimeKind.Utc);
    private const string SecretCanary = "sk_live_CANARY_DO_NOT_LEAK_9f8e7d6c5b4a";
    private const string ExternalIdCanary = "EXT-PRIVATE-NATIONAL-9988776655";

    private readonly CanonicalMappingValidator _validator = new();
    private readonly CanonicalQuarantineProcessor _quarantine = new();

    private static CanonicalEntityContract CreateFullContract(
        bool allowUnknownFields = false,
        CanonicalVersionCompatibilityMode compatibility =
            CanonicalVersionCompatibilityMode.SameMajorUpToConsumerMinor
    ) =>
        new(
            ContractKey: "commerce.order-snapshot",
            ContractVersion: new CanonicalContractVersion(1, 2, 0),
            Fields:
            [
                new("title", CanonicalFieldKind.Text, IsRequired: true, IsNullable: false, MaxLength: 100),
                new("quantity", CanonicalFieldKind.WholeNumber, IsRequired: true, IsNullable: false, MinDecimal: 1, MaxDecimal: 1000),
                new("amount", CanonicalFieldKind.DecimalNumber, IsRequired: true, IsNullable: false, MinDecimal: 0m, MaxDecimal: 999999.99m, MaxDecimalScale: 2),
                new("active", CanonicalFieldKind.Boolean, IsRequired: true, IsNullable: false),
                new("occurredAt", CanonicalFieldKind.UtcTimestamp, IsRequired: true, IsNullable: false),
                new("billingDate", CanonicalFieldKind.CalendarDate, IsRequired: false, IsNullable: true),
                new("referenceId", CanonicalFieldKind.Uuid, IsRequired: true, IsNullable: false),
                new("currency", CanonicalFieldKind.CurrencyCode, IsRequired: true, IsNullable: false),
                new("country", CanonicalFieldKind.CountryCode, IsRequired: true, IsNullable: false),
                new("language", CanonicalFieldKind.LanguageCode, IsRequired: true, IsNullable: false),
                new("contactEmail", CanonicalFieldKind.Email, IsRequired: true, IsNullable: false, Sensitivity: CanonicalSensitivityLevel.PersonalData, MaxLength: 200),
                new("contactPhone", CanonicalFieldKind.Phone, IsRequired: false, IsNullable: true, Sensitivity: CanonicalSensitivityLevel.PersonalData, MaxLength: 64, DefaultRegionCode: "EG"),
                new("status", CanonicalFieldKind.EnumValue, IsRequired: true, IsNullable: false, AllowedValues: ["Pending", "Confirmed", "Cancelled"]),
                new("externalRef", CanonicalFieldKind.ExternalIdentifier, IsRequired: true, IsNullable: false, MaxLength: 80),
                new("metadata", CanonicalFieldKind.StructuredObject, IsRequired: false, IsNullable: true),
                new("tags", CanonicalFieldKind.StructuredArray, IsRequired: false, IsNullable: true),
            ],
            SupportedSourceSystems: new HashSet<string>(["stripe", "legacy-erp"], StringComparer.OrdinalIgnoreCase),
            AllowUnknownFields: allowUnknownFields,
            VersionCompatibility: compatibility
        );

    [Theory]
    [InlineData("""{"mass":{"value":1.25,"unit":"kg"}}""", true)]
    [InlineData("""{"mass":{"unit":"kg","value":1.25}}""", true)]
    [InlineData("""{"mass":null}""", true)]
    [InlineData("{}", true)]
    [InlineData("""{"mass":1.25}""", false)]
    [InlineData("""{"mass":{"value":1250,"unit":"g"}}""", false)]
    [InlineData("""{"mass":{"value":1.25,"unit":"KG"}}""", false)]
    [InlineData("""{"mass":{"value":1.25,"unit":"kg "}}""", false)]
    [InlineData("""{"mass":{"value":1.25,"unit":"g","unit":"kg"}}""", false)]
    [InlineData("""{"mass":{"value":1.25,"value":2,"unit":"kg"}}""", false)]
    [InlineData("""{"mass":{"value":1.25,"unit":"kg","extra":1}}""", false)]
    [InlineData("""{"mass":{"value":1.255,"unit":"kg"}}""", false)]
    public void UnitContract_RequiresExactUnitsWithoutConversion(string json, bool valid)
    {
        var contract = CreateFullContract() with
        {
            Fields = [new("mass", CanonicalFieldKind.DecimalNumber, MaxDecimalScale: 2) { Unit = "kg" }],
        };
        var envelope = CreateValidEnvelope(overrideFields: ParseFields(json));
        var result = _validator.ValidateDetailed(envelope, contract, FixedUtcNow);

        Assert.Equal(valid, result.IsValid);
        if (valid && envelope.Fields.TryGetValue("mass", out var input) && input.ValueKind != JsonValueKind.Null)
        {
            var mass = result.Record!.Values["mass"];
            Assert.Equal(1.25m, mass.Value);
            Assert.Equal("kg", mass.Unit);
        }
        if (!valid)
        {
            Assert.Null(result.Record);
            var decision = _quarantine.Evaluate(envelope, contract, [], FixedUtcNow);
            Assert.Equal(CanonicalDisposition.Quarantined, decision.Disposition);
        }
    }

    [Theory]
    [InlineData(CanonicalFieldKind.Text, "kg")]
    [InlineData(CanonicalFieldKind.DecimalNumber, "")]
    [InlineData(CanonicalFieldKind.WholeNumber, " m")]
    public void UnitContract_RejectsInvalidDeclarationsEvenIfAbsent(CanonicalFieldKind kind, string unit)
    {
        var contract = CreateFullContract() with { Fields = [new("mass", kind) { Unit = unit }] };
        var result = _validator.ValidateDetailed(
            CreateValidEnvelope(overrideFields: ParseFields("{}")), contract, FixedUtcNow
        );
        Assert.Contains(result.Issues, issue => issue.Code == CanonicalContractErrorCodes.ContractInvalid);
    }

    [Fact]
    public void WholeNumberUnit_MatchesExactlyAndDoesNotDiscloseUntrustedUnits()
    {
        var contract = CreateFullContract() with
        {
            Fields = [new("duration", CanonicalFieldKind.WholeNumber) { Unit = "ms" }],
        };
        var envelope = CreateValidEnvelope(
            overrideFields: ParseFields("""{"duration":{"value":100,"unit":"ms"}}""")
        );
        var result = _validator.ValidateDetailed(envelope, contract, FixedUtcNow);
        Assert.Equal(100L, result.Record!.Values["duration"].Value);
        var invalid = envelope with
        {
            Fields = ParseFields($$$"""{"duration":{"value":100,"unit":"{{{ExternalIdCanary}}}"}}"""),
        };
        var rejected = _validator.ValidateDetailed(invalid, contract, FixedUtcNow);
        var issue = Assert.Single(rejected.Issues);
        Assert.Equal(CanonicalContractErrorCodes.FieldUnitMismatch, issue.Code);
        Assert.DoesNotContain(ExternalIdCanary, issue.Message);
    }

    private static Dictionary<string, JsonElement> ParseFields(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var dict = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var prop in doc.RootElement.EnumerateObject())
        {
            dict[prop.Name] = prop.Value.Clone();
        }

        return dict;
    }

    private static CanonicalContractEnvelope CreateValidEnvelope(
        CanonicalContractVersion? sourceVersion = null,
        string sourceSystem = "stripe",
        IReadOnlyDictionary<string, JsonElement>? overrideFields = null,
        IReadOnlyList<CanonicalExternalIdentifier>? externalIds = null,
        DateTime? capturedAtUtc = null
    )
    {
        var fields =
            overrideFields
            ?? ParseFields(
                $$"""
                {
                  "title": "Season Pass",
                  "quantity": 3,
                  "amount": 1250.50,
                  "active": true,
                  "occurredAt": "2026-12-31T12:30:00+03:00",
                  "billingDate": "2026-12-31",
                  "referenceId": "33333333-3333-3333-3333-333333333333",
                  "currency": "EGP",
                  "country": "EG",
                  "language": "ar",
                  "contactEmail": "Buyer+Tag@BÜCHER.DE",
                  "contactPhone": "+٢٠ (١٠) ١٢٣٤-٥٦٧٨",
                  "status": "Confirmed",
                  "externalRef": "{{ExternalIdCanary}}",
                  "metadata": { "channel": "web" },
                  "tags": ["vip", "annual"]
                }
                """
            );

        return new CanonicalContractEnvelope(
            TenantId: TenantA,
            TargetContractKey: "commerce.order-snapshot",
            Source: new CanonicalSourceVersion(
                sourceSystem,
                "order",
                sourceVersion ?? new CanonicalContractVersion(1, 1, 0),
                "rev-42"
            ),
            ExternalIdentifiers: externalIds
                ??
                [
                    new CanonicalExternalIdentifier(
                        "stripe",
                        "order_id",
                        ExternalIdCanary,
                        IsPrimary: true
                    ),
                ],
            Fields: fields,
            CorrelationId: "corr-993",
            CapturedAtUtc: capturedAtUtc ?? FixedUtcNow
        );
    }

    [Theory]
    [InlineData("0.0.0", true, 0, 0, 0)]
    [InlineData("1.2.3", true, 1, 2, 3)]
    [InlineData("10.20.30", true, 10, 20, 30)]
    [InlineData("", false, 0, 0, 0)]
    [InlineData("1.0", false, 0, 0, 0)]
    [InlineData("1.0.0.1", false, 0, 0, 0)]
    [InlineData("01.0.0", false, 0, 0, 0)]
    [InlineData("1.02.0", false, 0, 0, 0)]
    [InlineData("-1.0.0", false, 0, 0, 0)]
    [InlineData("1.0.0-alpha", false, 0, 0, 0)]
    [InlineData(" 1.0.0", false, 0, 0, 0)]
    public void ContractVersion_TryParse_EnforcesStrictSemVerTriple(
        string raw,
        bool expectedOk,
        int major,
        int minor,
        int patch
    )
    {
        var ok = CanonicalContractVersion.TryParse(raw, out var parsed);
        Assert.Equal(expectedOk, ok);
        if (expectedOk)
        {
            Assert.Equal(major, parsed.Major);
            Assert.Equal(minor, parsed.Minor);
            Assert.Equal(patch, parsed.Patch);
            Assert.Equal(raw, parsed.ToString());
        }
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"value":null}""")]
    public void UnsupportedKind_InvalidatesEvenAnAbsentOrNullField(string json)
    {
        var contract = CreateFullContract() with
        {
            Fields =
            [
                new CanonicalFieldSemanticDescriptor(
                    "value",
                    default,
                    IsRequired: false,
                    IsNullable: true
                ),
            ],
        };
        var output = _validator.ValidateDetailed(
            CreateValidEnvelope(overrideFields: ParseFields(json)),
            contract,
            FixedUtcNow
        );
        Assert.Contains(output.Issues, issue =>
            issue.Code == CanonicalContractErrorCodes.ContractInvalid
        );
    }

    [Fact]
    public void ContractVersion_CompatibilityAndOperators_MatchDeclaredModes()
    {
        var v100 = new CanonicalContractVersion(1, 0, 0);
        var v110 = new CanonicalContractVersion(1, 1, 0);
        var v110Copy = new CanonicalContractVersion(1, 1, 0);
        var v120 = new CanonicalContractVersion(1, 2, 0);
        var v130 = new CanonicalContractVersion(1, 3, 0);
        var v200 = new CanonicalContractVersion(2, 0, 0);

        Assert.True(v100 < v110);
        Assert.True(v110 <= v110Copy);
        Assert.True(v130 > v120);
        Assert.True(v200 >= v130);

        Assert.False(v110.IsCompatibleWith(v120, CanonicalVersionCompatibilityMode.Exact));
        Assert.True(v120.IsCompatibleWith(v120, CanonicalVersionCompatibilityMode.Exact));

        Assert.True(v110.IsCompatibleWith(v120, CanonicalVersionCompatibilityMode.SameMajorUpToConsumerMinor));
        Assert.False(v130.IsCompatibleWith(v120, CanonicalVersionCompatibilityMode.SameMajorUpToConsumerMinor));
        Assert.False(v200.IsCompatibleWith(v120, CanonicalVersionCompatibilityMode.SameMajorUpToConsumerMinor));

        Assert.True(v130.IsCompatibleWith(v120, CanonicalVersionCompatibilityMode.SameMajorAnyMinor));
        Assert.False(v200.IsCompatibleWith(v120, CanonicalVersionCompatibilityMode.SameMajorAnyMinor));
    }

    [Fact]
    public void Validate_ValidFullEnvelope_PreservesTypedSemanticsAndUtcAndClonedJson()
    {
        var result = _validator.Validate(CreateValidEnvelope(), CreateFullContract(), FixedUtcNow);

        Assert.True(result.IsSuccess);
        var record = result.Value;
        Assert.Equal(TenantA, record.TenantId);
        Assert.Equal(new CanonicalContractVersion(1, 2, 0), record.ContractVersion);
        Assert.Equal(DateTimeKind.Utc, record.ValidatedAtUtc.Kind);
        Assert.Equal("Season Pass", record.Values["title"].Value);
        Assert.Equal(3L, record.Values["quantity"].Value);
        Assert.Equal(1250.50m, record.Values["amount"].Value);
        Assert.Equal(true, record.Values["active"].Value);

        var occurredAt = Assert.IsType<DateTime>(record.Values["occurredAt"].Value);
        Assert.Equal(DateTimeKind.Utc, occurredAt.Kind);
        Assert.Equal(new DateTime(2026, 12, 31, 9, 30, 0, DateTimeKind.Utc), occurredAt);

        Assert.Equal(new DateOnly(2026, 12, 31), record.Values["billingDate"].Value);
        Assert.Equal(Guid.Parse("33333333-3333-3333-3333-333333333333"), record.Values["referenceId"].Value);
        Assert.Equal("EGP", record.Values["currency"].Value);
        Assert.Equal("EG", record.Values["country"].Value);
        Assert.Equal("ar", record.Values["language"].Value);

        var email = Assert.IsType<NormalizedSearchEmail>(record.Values["contactEmail"].Value);
        Assert.Equal("Buyer+Tag@xn--bcher-kva.de", email.SearchKey);

        var phone = Assert.IsType<NormalizedSearchPhone>(record.Values["contactPhone"].Value);
        Assert.Equal(PhoneSearchNormalizationStatus.RegionScopedDigits, phone.Status);
        Assert.Equal("EG:+201012345678", phone.SearchKey);
        Assert.Null(phone.E164);

        Assert.Equal("Confirmed", record.Values["status"].Value);
        Assert.Equal("web", Assert.IsType<JsonElement>(record.Values["metadata"].Value).GetProperty("channel").GetString());
        Assert.Equal(2, Assert.IsType<JsonElement>(record.Values["tags"].Value).GetArrayLength());
    }

    [Fact]
    public void Validate_NonUtcClock_ThrowsArgumentException()
    {
        var nonUtc = new DateTime(2026, 12, 31, 10, 0, 0, DateTimeKind.Unspecified);
        Assert.Throws<ArgumentException>(() =>
            _validator.Validate(CreateValidEnvelope(), CreateFullContract(), nonUtc)
        );
    }

    [Fact]
    public void Validate_IncompatibleVersionsAndSourcesAndNonUtcCapturedAt_AreExplicitlyRejected()
    {
        var contract = CreateFullContract();

        var majorMismatch = _validator.Validate(
            CreateValidEnvelope(sourceVersion: new CanonicalContractVersion(2, 0, 0)),
            contract,
            FixedUtcNow
        );
        Assert.True(majorMismatch.IsFailure);
        Assert.Equal(CanonicalContractErrorCodes.SourceVersionIncompatible, majorMismatch.Error.Code);

        var newerMinor = _validator.Validate(
            CreateValidEnvelope(sourceVersion: new CanonicalContractVersion(1, 3, 0)),
            contract,
            FixedUtcNow
        );
        Assert.True(newerMinor.IsFailure);
        Assert.Equal(CanonicalContractErrorCodes.SourceVersionIncompatible, newerMinor.Error.Code);

        var unsupportedSource = _validator.Validate(
            CreateValidEnvelope(sourceSystem: "unknown-vendor"),
            contract,
            FixedUtcNow
        );
        Assert.True(unsupportedSource.IsFailure);
        Assert.Equal(CanonicalContractErrorCodes.SourceUnsupported, unsupportedSource.Error.Code);

        var localCapturedAt = _validator.Validate(
            CreateValidEnvelope(capturedAtUtc: new DateTime(2026, 12, 31, 10, 0, 0, DateTimeKind.Local)),
            contract,
            FixedUtcNow
        );
        Assert.True(localCapturedAt.IsFailure);
        Assert.Equal(CanonicalContractErrorCodes.TimestampNotUtc, localCapturedAt.Error.Code);
    }

    [Theory]
    [InlineData("quantity", "\"3\"", CanonicalContractErrorCodes.FieldTypeMismatch)]
    [InlineData("quantity", "3.0", CanonicalContractErrorCodes.FieldLossyCoercion)]
    [InlineData("quantity", "3.5", CanonicalContractErrorCodes.FieldLossyCoercion)]
    [InlineData("quantity", "1e2", CanonicalContractErrorCodes.FieldLossyCoercion)]
    [InlineData("quantity", "9999999999999999999999999", CanonicalContractErrorCodes.FieldOutOfRange)]
    [InlineData("quantity", "1001", CanonicalContractErrorCodes.FieldOutOfRange)]
    [InlineData("amount", "\"12.50\"", CanonicalContractErrorCodes.FieldTypeMismatch)]
    [InlineData("amount", "1.5e2", CanonicalContractErrorCodes.FieldLossyCoercion)]
    [InlineData("amount", "12.345", CanonicalContractErrorCodes.FieldScaleExceeded)]
    [InlineData("amount", "-1.00", CanonicalContractErrorCodes.FieldOutOfRange)]
    [InlineData("active", "\"true\"", CanonicalContractErrorCodes.FieldTypeMismatch)]
    [InlineData("active", "1", CanonicalContractErrorCodes.FieldTypeMismatch)]
    [InlineData("occurredAt", "\"2026-12-31T10:00:00\"", CanonicalContractErrorCodes.TimestampNotUtc)]
    [InlineData("occurredAt", "\"2026-02-30T10:00:00Z\"", CanonicalContractErrorCodes.TimestampInvalid)]
    [InlineData("billingDate", "\"2026-12-31T00:00:00Z\"", CanonicalContractErrorCodes.FieldLossyCoercion)]
    [InlineData("billingDate", "\"31/12/2026\"", CanonicalContractErrorCodes.FieldTypeMismatch)]
    [InlineData("referenceId", "\"33333333333333333333333333333333\"", CanonicalContractErrorCodes.FieldTypeMismatch)]
    [InlineData("currency", "\"ZZZ\"", CanonicalContractErrorCodes.ReferenceDataInvalid)]
    [InlineData("currency", "\"XTS\"", CanonicalContractErrorCodes.ReferenceDataInvalid)]
    [InlineData("country", "\"ZZ\"", CanonicalContractErrorCodes.ReferenceDataInvalid)]
    [InlineData("country", "\"EGY\"", CanonicalContractErrorCodes.ReferenceDataInvalid)]
    [InlineData("language", "\"iw\"", CanonicalContractErrorCodes.ReferenceDataInvalid)]
    [InlineData("contactEmail", "\"bad email@example.com\"", CanonicalContractErrorCodes.EmailInvalid)]
    [InlineData("contactEmail", "\"REDACTED\"", CanonicalContractErrorCodes.MaskedSentinelRejected)]
    [InlineData("contactPhone", "\"2.01E+12\"", CanonicalContractErrorCodes.FieldLossyCoercion)]
    [InlineData("contactPhone", "\"+1 800 FLOWERS\"", CanonicalContractErrorCodes.PhoneInvalid)]
    [InlineData("status", "\"confirmed\"", CanonicalContractErrorCodes.EnumInvalid)]
    [InlineData("status", "\"Archived\"", CanonicalContractErrorCodes.EnumInvalid)]
    [InlineData("externalRef", "\"   \"", CanonicalContractErrorCodes.ExternalIdentifierInvalid)]
    [InlineData("title", "null", CanonicalContractErrorCodes.FieldNullNotAllowed)]
    public void Validate_InvalidOrLossyField_RejectsWithExactCodeAndZeroRawValueLeak(
        string fieldKey,
        string jsonValue,
        string expectedCode
    )
    {
        var fields = new Dictionary<string, JsonElement>(CreateValidEnvelope().Fields, StringComparer.Ordinal);
        using var patchDoc = JsonDocument.Parse(jsonValue);
        fields[fieldKey] = patchDoc.RootElement.Clone();

        var result = _validator.Validate(
            CreateValidEnvelope(overrideFields: fields),
            CreateFullContract(),
            FixedUtcNow
        );

        Assert.True(result.IsFailure);
        Assert.Equal(expectedCode, result.Error.Code);
        Assert.DoesNotContain(ExternalIdCanary, result.Error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("bad email@example.com", result.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_PhoneWithoutRegion_ReturnsPhoneRegionRequired()
    {
        var contract = new CanonicalEntityContract(
            "party.contact-check",
            new CanonicalContractVersion(1, 0, 0),
            [new("phone", CanonicalFieldKind.Phone, IsRequired: true, IsNullable: false)]
        );
        var envelope = new CanonicalContractEnvelope(
            TenantA,
            "party.contact-check",
            new("crm", "contact", new(1, 0, 0)),
            [new("crm", "contact", "C-1")],
            ParseFields("""{ "phone": "01012345678" }""")
        );

        var result = _validator.Validate(envelope, contract, FixedUtcNow);
        Assert.True(result.IsFailure);
        Assert.Equal(CanonicalContractErrorCodes.PhoneRegionRequired, result.Error.Code);
    }

    [Fact]
    public void Validate_SecretFieldEvenWhenUnknownFieldsAllowed_IsRejectedAndRedacted()
    {
        var fields = new Dictionary<string, JsonElement>(CreateValidEnvelope().Fields, StringComparer.Ordinal);
        using var secretDoc = JsonDocument.Parse($"\"{SecretCanary}\"");
        fields["apiKey"] = secretDoc.RootElement.Clone();

        var result = _validator.Validate(
            CreateValidEnvelope(overrideFields: fields),
            CreateFullContract(allowUnknownFields: true),
            FixedUtcNow
        );

        Assert.True(result.IsFailure);
        Assert.Equal(CanonicalContractErrorCodes.FieldForbiddenSecret, result.Error.Code);
        Assert.DoesNotContain(SecretCanary, result.Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_MissingRequiredAndAmbiguousCasing_ReturnsAllSortedIssues()
    {
        var fields = new Dictionary<string, JsonElement>(CreateValidEnvelope().Fields, StringComparer.Ordinal);
        fields.Remove("currency");
        using var dupDoc = JsonDocument.Parse("\"DuplicateTitle\"");
        fields["Title"] = dupDoc.RootElement.Clone();

        var output = _validator.ValidateDetailed(
            CreateValidEnvelope(overrideFields: fields),
            CreateFullContract(),
            FixedUtcNow
        );

        Assert.False(output.IsValid);
        Assert.Null(output.Record);
        // Issues sort by the canonical key, independent of the spelling supplied in the payload.
        Assert.Equal(["currency", "title"], output.Issues.Select(i => i.FieldKey).ToArray());
        Assert.Equal(
            [CanonicalContractErrorCodes.FieldMissing, CanonicalContractErrorCodes.FieldAmbiguous],
            output.Issues.Select(i => i.Code).ToArray()
        );
    }

    [Fact]
    public void Quarantine_UniqueMatchAndNewCandidate_AcceptsCleanly()
    {
        var envelope = CreateValidEnvelope();
        var contract = CreateFullContract();
        var extId = envelope.ExternalIdentifiers[0];

        var newDecision = _quarantine.Evaluate(envelope, contract, [], FixedUtcNow);
        Assert.Equal(CanonicalDisposition.Accepted, newDecision.Disposition);
        Assert.True(newDecision.IsNewRecordCandidate);
        Assert.Null(newDecision.ResolvedInternalEntityId);
        Assert.NotNull(newDecision.ValidatedRecord);
        Assert.Null(newDecision.QuarantineRecord);

        var uniqueDecision = _quarantine.Evaluate(
            envelope,
            contract,
            [new CanonicalExternalIdentifierMatch(extId, TenantA, [EntityOne])],
            FixedUtcNow
        );
        Assert.Equal(CanonicalDisposition.Accepted, uniqueDecision.Disposition);
        Assert.False(uniqueDecision.IsNewRecordCandidate);
        Assert.Equal(EntityOne, uniqueDecision.ResolvedInternalEntityId);
        Assert.NotNull(uniqueDecision.ValidatedRecord);
        Assert.Null(uniqueDecision.QuarantineRecord);
    }

    [Fact]
    public void Quarantine_AmbiguousSingleExternalId_QuarantinesWithZeroAutoMergeAndRedactedFingerprint()
    {
        var envelope = CreateValidEnvelope();
        var extId = envelope.ExternalIdentifiers[0];

        var decision = _quarantine.Evaluate(
            envelope,
            CreateFullContract(),
            [new CanonicalExternalIdentifierMatch(extId, TenantA, [EntityOne, EntityTwo])],
            FixedUtcNow
        );

        Assert.Equal(CanonicalDisposition.Quarantined, decision.Disposition);
        Assert.Null(decision.ResolvedInternalEntityId);
        Assert.False(decision.IsNewRecordCandidate);
        Assert.Null(decision.ValidatedRecord);

        var q = Assert.IsType<CanonicalQuarantineRecord>(decision.QuarantineRecord);
        Assert.Equal(CanonicalQuarantineReason.AmbiguousExternalIdentifierMatch, q.Reason);
        Assert.True(q.RequiresManualResolution);
        Assert.False(q.AllowsAutomaticMerge);
        Assert.Equal(DateTimeKind.Utc, q.QuarantinedAtUtc.Kind);
        Assert.Single(q.IdentifierFingerprints);
        Assert.StartsWith("sha256:", q.IdentifierFingerprints[0], StringComparison.Ordinal);
        Assert.DoesNotContain(ExternalIdCanary, q.RedactedDiagnosticSummary, StringComparison.Ordinal);
        Assert.DoesNotContain(ExternalIdCanary, q.IdentifierFingerprints[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Quarantine_TwoExternalIdsMatchingDifferentEntities_QuarantinesCrossEntityConflict()
    {
        var id1 = new CanonicalExternalIdentifier("stripe", "order_id", "ORD-1", IsPrimary: true);
        var id2 = new CanonicalExternalIdentifier("legacy-erp", "invoice_id", "INV-9");
        var envelope = CreateValidEnvelope(externalIds: [id1, id2]);

        var decision = _quarantine.Evaluate(
            envelope,
            CreateFullContract(),
            [new(id1, TenantA, [EntityOne]), new(id2, TenantA, [EntityTwo])],
            FixedUtcNow
        );

        Assert.Equal(CanonicalDisposition.Quarantined, decision.Disposition);
        Assert.Null(decision.ResolvedInternalEntityId);
        var q = Assert.IsType<CanonicalQuarantineRecord>(decision.QuarantineRecord);
        Assert.Equal(CanonicalQuarantineReason.CrossEntityExternalIdentifierConflict, q.Reason);
        Assert.False(q.AllowsAutomaticMerge);
    }

    [Fact]
    public void Quarantine_DuplicateConflictingAndCaseSensitiveIdentifiers_NeverSilentlyMerge()
    {
        var dupId = new CanonicalExternalIdentifier("stripe", "order_id", "ORD-1");
        var dupDecision = _quarantine.Evaluate(
            CreateValidEnvelope(externalIds: [dupId, dupId]),
            CreateFullContract(),
            [],
            FixedUtcNow
        );
        Assert.Equal(CanonicalDisposition.Quarantined, dupDecision.Disposition);
        Assert.Equal(
            CanonicalQuarantineReason.DuplicateExternalIdentifierInPayload,
            dupDecision.QuarantineRecord!.Reason
        );

        var conflictDecision = _quarantine.Evaluate(
            CreateValidEnvelope(
                externalIds:
                [
                    new("stripe", "order_id", "001AbC"),
                    new("stripe", "order_id", "001abc"),
                ]
            ),
            CreateFullContract(),
            [],
            FixedUtcNow
        );
        Assert.Equal(CanonicalDisposition.Quarantined, conflictDecision.Disposition);
        Assert.Equal(
            CanonicalQuarantineReason.ConflictingExternalIdentifierInPayload,
            conflictDecision.QuarantineRecord!.Reason
        );
    }

    [Fact]
    public void Quarantine_SameProviderAndValue_CannotResolveAcrossAccounts()
    {
        var original = CreateValidEnvelope();
        var first = original.ExternalIdentifiers[0] with { AccountId = Guid.NewGuid() };
        var second = first with { AccountId = Guid.NewGuid() };
        var envelope = original with { ExternalIdentifiers = [first] };
        var contract = CreateFullContract();

        var valid = _quarantine.Evaluate(
            envelope,
            contract,
            [new(first, TenantA, [EntityOne])],
            FixedUtcNow
        );
        Assert.Equal(EntityOne, valid.ResolvedInternalEntityId);
        var others = new[]
        {
            second,
            original.ExternalIdentifiers[0],
            first with
            {
                SourceSystem = "other",
            },
        };
        foreach (var unrelated in others)
        {
            var result = _quarantine.Evaluate(
                envelope,
                contract,
                [new(unrelated, TenantA, [EntityOne])],
                FixedUtcNow
            );
            Assert.Null(result.ResolvedInternalEntityId);
            var record = Assert.IsType<CanonicalQuarantineRecord>(result.QuarantineRecord);
            Assert.Contains("CANONICAL_EXTERNAL_ID_MATCH_UNRELATED", record.IssueCodes);
            Assert.Equal(first.ToRedactedFingerprint(), Assert.Single(record.IdentifierFingerprints));
            Assert.NotEqual(first.ToRedactedFingerprint(), unrelated.ToRedactedFingerprint());
        }

        var invalid = _quarantine.Evaluate(
            original with
            {
                ExternalIdentifiers = [first with { AccountId = Guid.Empty }],
            },
            contract,
            [],
            FixedUtcNow
        );
        Assert.Equal(CanonicalDisposition.Quarantined, invalid.Disposition);
    }

    [Fact]
    public void Quarantine_ScopeComponentsWithSeparators_RemainDistinct()
    {
        var original = CreateValidEnvelope();
        var first = new CanonicalExternalIdentifier("vendor:branch", "order", "value");
        var second = new CanonicalExternalIdentifier("vendor", "branch:order", "value");
        var result = _quarantine.Evaluate(
            original with
            {
                ExternalIdentifiers = [first],
            },
            CreateFullContract(),
            [new(second, TenantA, [EntityOne])],
            FixedUtcNow
        );
        Assert.Null(result.ResolvedInternalEntityId);
        Assert.Contains("CANONICAL_EXTERNAL_ID_MATCH_UNRELATED", result.QuarantineRecord!.IssueCodes);
    }

    [Fact]
    public void Quarantine_CrossTenantMatchAndUnrelatedMatch_AreRejectedWithoutLeakage()
    {
        var envelope = CreateValidEnvelope();
        var extId = envelope.ExternalIdentifiers[0];

        var crossTenant = _quarantine.Evaluate(
            envelope,
            CreateFullContract(),
            [new(extId, TenantB, [EntityOne])],
            FixedUtcNow
        );
        Assert.Equal(CanonicalDisposition.Quarantined, crossTenant.Disposition);
        Assert.Null(crossTenant.ResolvedInternalEntityId);
        Assert.Equal(
            CanonicalQuarantineReason.TenantScopeMismatch,
            crossTenant.QuarantineRecord!.Reason
        );

        var unrelated = _quarantine.Evaluate(
            envelope,
            CreateFullContract(),
            [new(new("stripe", "order_id", "OTHER-999"), TenantA, [EntityOne])],
            FixedUtcNow
        );
        Assert.Equal(CanonicalDisposition.Quarantined, unrelated.Disposition);
        Assert.Contains("CANONICAL_EXTERNAL_ID_MATCH_UNRELATED", unrelated.QuarantineRecord!.IssueCodes);
    }

    [Fact]
    public void Quarantine_AmbiguousMatchPlusSecondIdentifier_RecordsBothReasons()
    {
        var id1 = new CanonicalExternalIdentifier("stripe", "order_id", "ORD-1", IsPrimary: true);
        var id2 = new CanonicalExternalIdentifier("legacy-erp", "invoice_id", "INV-9");
        var envelope = CreateValidEnvelope(externalIds: [id1, id2]);

        var decision = _quarantine.Evaluate(
            envelope,
            CreateFullContract(),
            [new(id1, TenantA, [EntityOne, EntityTwo]), new(id2, TenantA, [EntityTwo])],
            FixedUtcNow
        );

        var q = Assert.IsType<CanonicalQuarantineRecord>(decision.QuarantineRecord);
        Assert.Equal(CanonicalQuarantineReason.AmbiguousExternalIdentifierMatch, q.Reason);
        Assert.Contains(
            CanonicalQuarantineReason.CrossEntityExternalIdentifierConflict,
            q.SecondaryReasons
        );
    }

    [Fact]
    public void Quarantine_SecretKeyAsFieldNameAndBiDiControls_AreSanitizedAndDeterministic()
    {
        var tokenAsKey = "bearer_\u202E" + new string('X', 80) + SecretCanary;
        var fields = new Dictionary<string, JsonElement>(CreateValidEnvelope().Fields, StringComparer.Ordinal);
        using var secretDoc = JsonDocument.Parse($"\"{SecretCanary}\"");
        fields[tokenAsKey] = secretDoc.RootElement.Clone();

        var env1 = CreateValidEnvelope(
            sourceVersion: new CanonicalContractVersion(2, 0, 0),
            overrideFields: fields
        );
        var env2 = CreateValidEnvelope(
            sourceVersion: new CanonicalContractVersion(2, 0, 0),
            overrideFields: fields.Reverse().ToDictionary(k => k.Key, v => v.Value, StringComparer.Ordinal)
        );

        var d1 = _quarantine.Evaluate(env1, CreateFullContract(), [], FixedUtcNow);
        var d2 = _quarantine.Evaluate(env2, CreateFullContract(), [], FixedUtcNow);

        Assert.Equal(CanonicalDisposition.Quarantined, d1.Disposition);
        var q1 = Assert.IsType<CanonicalQuarantineRecord>(d1.QuarantineRecord);
        var q2 = Assert.IsType<CanonicalQuarantineRecord>(d2.QuarantineRecord);
        Assert.Equal(q1.QuarantineId, q2.QuarantineId);
        Assert.Equal(CanonicalQuarantineReason.IncompatibleSourceVersion, q1.Reason);
        Assert.True(q1.RedactedDiagnosticSummary.Length <= CanonicalDiagnosticSanitizer.MaxDiagnosticSummaryLength);
        Assert.DoesNotContain(SecretCanary, q1.RedactedDiagnosticSummary, StringComparison.Ordinal);
        Assert.DoesNotContain("\u202E", q1.RedactedDiagnosticSummary, StringComparison.Ordinal);
        Assert.All(q1.AffectedFieldKeys, k => Assert.DoesNotContain(SecretCanary, k, StringComparison.Ordinal));
    }

    [Fact]
    public void UntrustedKeyAndSourceMetadataNeverAppearInQuarantine()
    {
        var original = CreateValidEnvelope();
        var envelope = original with
        {
            CorrelationId = "customer@example.com",
            Source = original.Source with
            {
                SourceRecordVersion = ExternalIdCanary,
                SourceSystem = SecretCanary,
                SchemaName = "schema\u202E" + SecretCanary,
            },
            Fields = new Dictionary<string, JsonElement>(original.Fields)
            {
                [SecretCanary] = JsonSerializer.SerializeToElement(42),
            },
        };

        var contract = CreateFullContract();
        var output = _validator.ValidateDetailed(envelope, contract, FixedUtcNow);
        Assert.DoesNotContain(SecretCanary, JsonSerializer.Serialize(output.Issues), StringComparison.Ordinal);
        var decision = _quarantine.Evaluate(envelope, contract, [], FixedUtcNow);
        var record = Assert.IsType<CanonicalQuarantineRecord>(decision.QuarantineRecord);
        var serialized = JsonSerializer.Serialize(record);
        Assert.DoesNotContain(SecretCanary, serialized, StringComparison.Ordinal);
        Assert.DoesNotContain(ExternalIdCanary, serialized, StringComparison.Ordinal);
        Assert.DoesNotContain("customer@example.com", serialized, StringComparison.Ordinal);
    }

    [Fact]
    public void AmbiguousKeysCannotSelectTheFirstTypedValue()
    {
        var fields = new Dictionary<string, JsonElement>(CreateValidEnvelope().Fields, StringComparer.Ordinal)
        {
            ["TITLE"] = JsonSerializer.SerializeToElement(42),
        };
        var first = CreateValidEnvelope(overrideFields: fields);
        var reversed = first with
        {
            Fields = fields.Reverse().ToDictionary(p => p.Key, p => p.Value),
        };
        var contract = CreateFullContract();
        var a = _validator.ValidateDetailed(first, contract, FixedUtcNow);
        var b = _validator.ValidateDetailed(reversed, contract, FixedUtcNow);
        Assert.Equal(CanonicalContractErrorCodes.FieldAmbiguous, Assert.Single(a.Issues).Code);
        Assert.Equal(a.Issues.ToArray(), b.Issues.ToArray());
    }

    [Theory]
    [InlineData("metadata", "{\"data\":[{\"apiKey\":\"sensitive\"}]}")]
    [InlineData("tags", "[{\"data\":{\"apiKey\":\"sensitive\"}}]")]
    public void NestedSecretFieldsAreRejectedWithoutDisclosure(string key, string raw)
    {
        var fields = new Dictionary<string, JsonElement>(CreateValidEnvelope().Fields)
        {
            [key] = JsonSerializer.Deserialize<JsonElement>(raw),
        };
        var result = _validator.ValidateDetailed(
            CreateValidEnvelope(overrideFields: fields),
            CreateFullContract(),
            FixedUtcNow
        );
        var issue = Assert.Single(result.Issues);
        Assert.Equal(CanonicalContractErrorCodes.FieldForbiddenSecret, issue.Code);
        Assert.Equal(key, issue.FieldKey);
        Assert.DoesNotContain("apiKey", issue.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("sensitive", issue.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("1.00000000000000000000000000001", false)]
    [InlineData("1.00000000000000000000000000000", true)]
    [InlineData("1.0", true)]
    [InlineData("-0.0", true)]
    public void DecimalMappingRejectsRoundingEvenWithoutScaleLimit(string raw, bool expected)
    {
        var fields = new Dictionary<string, JsonElement>(CreateValidEnvelope().Fields)
        {
            ["amount"] = JsonSerializer.Deserialize<JsonElement>(raw),
        };
        var contract = CreateFullContract();
        contract = contract with
        {
            Fields = contract.Fields.Select(f => f with { MaxDecimalScale = null }).ToArray(),
        };
        var result = _validator.ValidateDetailed(CreateValidEnvelope(overrideFields: fields), contract, FixedUtcNow);
        Assert.Equal(expected, result.IsValid);
        if (!expected)
            Assert.Equal(CanonicalContractErrorCodes.FieldLossyCoercion, Assert.Single(result.Issues).Code);
    }

    [Theory]
    [InlineData("status")]
    [InlineData("referenceId")]
    public void StringLengthGuardAlsoAppliesToCodedFields(string key)
    {
        var contract = CreateFullContract();
        contract = contract with
        {
            Fields = contract.Fields.Select(f => f.FieldKey == key ? f with { MaxLength = 3 } : f).ToArray(),
        };
        var output = _validator.ValidateDetailed(CreateValidEnvelope(), contract, FixedUtcNow);
        Assert.Equal(CanonicalContractErrorCodes.FieldMaxLengthExceeded, Assert.Single(output.Issues).Code);
    }

    [Fact]
    public void QuarantineExcludesUnrelatedRowsAndCombinesRepeatedMatches()
    {
        var envelope = CreateValidEnvelope();
        var id = envelope.ExternalIdentifiers[0];
        var decision = _quarantine.Evaluate(
            envelope,
            CreateFullContract(),
            [
                new(id, TenantA, [EntityOne]),
                new(id, TenantA, [EntityTwo]),
                new(id with { Value = "other" }, TenantA, [EntityOne]),
            ],
            FixedUtcNow
        );
        var q = Assert.IsType<CanonicalQuarantineRecord>(decision.QuarantineRecord);
        Assert.Contains("CANONICAL_EXTERNAL_ID_AMBIGUOUS_MATCH", q.IssueCodes);
        Assert.DoesNotContain("CANONICAL_EXTERNAL_ID_CROSS_ENTITY_CONFLICT", q.IssueCodes);
    }

    [Fact]
    public void NullMatchListCannotBecomeANewEntityCandidate()
    {
        var envelope = CreateValidEnvelope();
        var id = envelope.ExternalIdentifiers[0];
        var decision = _quarantine.Evaluate(envelope, CreateFullContract(), [new(id, TenantA, null!)], FixedUtcNow);
        Assert.Equal(CanonicalDisposition.Quarantined, decision.Disposition);
        Assert.False(decision.IsNewRecordCandidate);
        Assert.True(_quarantine.Evaluate(envelope, CreateFullContract(), [new(id, TenantA, [])], FixedUtcNow).IsNewRecordCandidate);
    }

    [Fact]
    public void Quarantine_MissingExternalId_RespectsRequireFlag()
    {
        var envelope = CreateValidEnvelope(externalIds: []);

        var denied = _quarantine.Evaluate(
            envelope,
            CreateFullContract(),
            [],
            FixedUtcNow,
            requireExternalIdentifier: true
        );
        Assert.Equal(CanonicalDisposition.Quarantined, denied.Disposition);
        Assert.Equal(
            CanonicalQuarantineReason.MissingExternalIdentifier,
            denied.QuarantineRecord!.Reason
        );

        var allowed = _quarantine.Evaluate(
            envelope,
            CreateFullContract(),
            [],
            FixedUtcNow,
            requireExternalIdentifier: false
        );
        Assert.Equal(CanonicalDisposition.Accepted, allowed.Disposition);
        Assert.True(allowed.IsNewRecordCandidate);
    }
}
