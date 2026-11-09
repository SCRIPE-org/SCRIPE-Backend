using CustomFields.Application.History;

namespace CustomFields.Application.Tests.History;

/// <summary>
/// Classifier tests for Wave 6 row 6.6.
///
/// This is the whole correctness surface of the history read: everything else in the row is a query
/// with an allowlist. The classifier is pure, so it is tested exhaustively, and the coverage leans
/// hard on the one case that is easy to get wrong and silent when wrong — <b>a soft delete arrives
/// as an <c>Update</c>, not a <c>Delete</c></b>. A reader that groups on <c>EventType</c> shows
/// nothing at all for the most important event in a definition's life.
/// </summary>
public sealed class FieldHistoryClassifierTests
{
    private const string Create = "Create";
    private const string Update = "Update";
    private const string Delete = "Delete";

    [Fact]
    public void Classify_ShouldReportCreate_ForAnInsert()
    {
        FieldHistoryClassifier
            .Classify(Create, null, "{\"Key\":\"jersey_size\",\"IsActive\":true}")
            .Should()
            .Be(FieldHistoryChangeKind.Created);
    }

    [Fact]
    public void Classify_ShouldReportCreate_EvenThoughTheInsertPayloadCarriesIsDeletedFalse()
    {
        // A create payload contains EVERY property, IsDeleted among them. If the lifecycle-flag
        // check ran before the event-type check, every create in the history would be reported as a
        // "Restored" -- which reads as a real event and would be believed.
        FieldHistoryClassifier
            .Classify(Create, null, "{\"IsDeleted\":false,\"IsActive\":true}")
            .Should()
            .Be(FieldHistoryChangeKind.Created);
    }

    [Fact]
    public void Classify_ShouldReportDeleted_ForASoftDeleteArrivingAsAnUpdate()
    {
        // THE CENTRAL CASE. BaseDbContext converts Deleted -> Modified before the interceptor runs,
        // so this is the shape a real soft delete actually has on disk. If this returns Updated, the
        // history can never answer "who deleted this field?".
        FieldHistoryClassifier
            .Classify(
                Update,
                "{\"IsDeleted\":false}",
                "{\"IsDeleted\":true,\"DeletedAt\":\"2026-08-20T00:00:00Z\"}"
            )
            .Should()
            .Be(FieldHistoryChangeKind.Deleted);
    }

    [Fact]
    public void Classify_ShouldReportRestored_WhenIsDeletedGoesBackToFalse()
    {
        FieldHistoryClassifier
            .Classify(Update, "{\"IsDeleted\":true}", "{\"IsDeleted\":false}")
            .Should()
            .Be(FieldHistoryChangeKind.Restored);
    }

    [Fact]
    public void Classify_ShouldReportDeactivated_WhenIsActiveGoesFalse()
    {
        FieldHistoryClassifier
            .Classify(Update, "{\"IsActive\":true}", "{\"IsActive\":false}")
            .Should()
            .Be(FieldHistoryChangeKind.Deactivated);
    }

    [Fact]
    public void Classify_ShouldReportReactivated_WhenIsActiveGoesTrue()
    {
        FieldHistoryClassifier
            .Classify(Update, "{\"IsActive\":false}", "{\"IsActive\":true}")
            .Should()
            .Be(FieldHistoryChangeKind.Reactivated);
    }

    [Fact]
    public void Classify_ShouldPreferDeleted_WhenOneSaveFlippedBothFlags()
    {
        // A delete path that also clears IsActive produces one audit row carrying both. Reporting it
        // as a deactivation would hide the delete entirely -- there is no second row to fall back on.
        FieldHistoryClassifier
            .Classify(
                Update,
                "{\"IsDeleted\":false,\"IsActive\":true}",
                "{\"IsDeleted\":true,\"IsActive\":false}"
            )
            .Should()
            .Be(FieldHistoryChangeKind.Deleted);
    }

    [Fact]
    public void Classify_ShouldReportUpdated_ForAnOrdinaryPropertyChange()
    {
        FieldHistoryClassifier
            .Classify(Update, "{\"LabelEn\":\"Size\"}", "{\"LabelEn\":\"Jersey size\"}")
            .Should()
            .Be(FieldHistoryChangeKind.Updated);
    }

    [Fact]
    public void Classify_ShouldReportPurged_ForAHardDelete()
    {
        // The row genuinely left the database. Distinct from a soft delete because the retention
        // question -- "is this recoverable?" -- has opposite answers.
        FieldHistoryClassifier
            .Classify(Delete, "{\"Key\":\"jersey_size\"}", null)
            .Should()
            .Be(FieldHistoryChangeKind.Purged);
    }

    [Fact]
    public void Classify_ShouldReportDeleted_ForADeleteRowCarryingTheSoftDeleteMarker()
    {
        // Forward compatibility, deliberately: the interceptor branch that writes this marker is
        // currently dead code because of the Core ordering defect. If that defect is ever fixed,
        // real soft deletes start arriving here -- and without this they would every one be reported
        // as permanently purged, which is a far more alarming claim than the truth.
        FieldHistoryClassifier
            .Classify(Delete, "Soft Deleted", null)
            .Should()
            .Be(FieldHistoryChangeKind.Deleted);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("not json at all")]
    [InlineData("[1,2,3]")]
    [InlineData("\"a bare string\"")]
    public void Classify_ShouldFallBackToUpdated_ForAnUnusablePayload(string? newValues)
    {
        // The writer itself falls back to the literal "{}" when serialization throws, so malformed
        // payloads are a shape this reader must survive. A history page that 500s because one
        // historical row is unparseable is strictly worse than one reporting that row vaguely.
        FieldHistoryClassifier
            .Classify(Update, null, newValues)
            .Should()
            .Be(FieldHistoryChangeKind.Updated);
    }

    [Theory]
    [InlineData("{\"IsDeleted\":1}", FieldHistoryChangeKind.Deleted)]
    [InlineData("{\"IsDeleted\":0}", FieldHistoryChangeKind.Restored)]
    public void Classify_ShouldTolerateANumericBoolean(
        string newValues,
        FieldHistoryChangeKind expected
    )
    {
        // Some providers round-trip a bool column as 0/1. Mis-reading that as "no flag changed"
        // would silently downgrade a delete to an ordinary update on those providers only -- the
        // worst possible distribution for a bug, since it would never reproduce on PostgreSql.
        FieldHistoryClassifier.Classify(Update, null, newValues).Should().Be(expected);
    }

    [Fact]
    public void Classify_ShouldIgnoreAWrongCasedFlagName()
    {
        // Case-sensitive on purpose: the payload keys come from EF's model metadata and match the
        // CLR property names exactly. A case-insensitive lookup would only ever mask a rename.
        FieldHistoryClassifier
            .Classify(Update, null, "{\"isdeleted\":true}")
            .Should()
            .Be(FieldHistoryChangeKind.Updated);
    }

    [Fact]
    public void Classify_ShouldNotDiscardAnUnrecognisedEventType()
    {
        // Reported rather than dropped. A history that quietly omits rows is worse than one showing
        // a vague row -- the reader cannot tell the difference between "nothing happened" and
        // "something happened that I chose not to show you".
        FieldHistoryClassifier
            .Classify("SomethingNew", null, null)
            .Should()
            .Be(FieldHistoryChangeKind.Updated);
    }

    // ── The allowlist is a security boundary ─────────────────────────────────────────────────────

    [Fact]
    public void AllowedEntityTypes_ShouldContainNoValueBearingType()
    {
        // THE FENCE THAT MATTERS MOST IN THIS ROW. Value rows' audit payloads contain the values
        // themselves -- anything a tenant chose to store, including personal data about a minor.
        // Admitting one here would turn a definition-history page into a plaintext value-history
        // export that bypasses every field-restriction and visibility-rule check on the real value
        // read path.
        FieldHistoryClassifier
            .AllowedEntityTypes.Should()
            .NotIntersectWith(FieldHistoryClassifier.ValueBearingEntityTypes);
    }

    [Fact]
    public void ValueBearingEntityTypes_ShouldNameEveryValueTableInTheModule()
    {
        // Pins the LIST, not a count: a count assertion still passes after someone adds the wrong
        // name and drops a right one, which is exactly the edit this test needs to catch.
        FieldHistoryClassifier
            .ValueBearingEntityTypes.Should()
            .BeEquivalentTo(
                new[] { "EntityFieldValue", "EntityFieldValueOption", "CustomFieldValue" }
            );
    }

    [Fact]
    public void AllowedEntityTypes_ShouldCoverEveryDefinitionSideTable()
    {
        FieldHistoryClassifier
            .AllowedEntityTypes.Should()
            .BeEquivalentTo(
                new[]
                {
                    "CustomField",
                    "FieldDefinition",
                    "FieldVersion",
                    "FieldOption",
                    "FieldVisibilityRule",
                }
            );
    }

    [Fact]
    public void AllowedEntityTypes_ShouldMatchTheStoredEntityTypeExactly()
    {
        // AuditLog.EntityType is written as entry.Entity.GetType().Name, so a mismatch of even one
        // character returns an empty history rather than an error -- a failure mode that looks
        // exactly like "this field was never changed".
        FieldHistoryClassifier
            .AllowedEntityTypes.Should()
            .Contain(typeof(CustomFields.Domain.Entities.FieldVisibilityRule).Name);
    }

    // ── Display helpers ─────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("CustomField", "Field")]
    [InlineData("FieldDefinition", "Definition")]
    [InlineData("FieldVersion", "Version")]
    [InlineData("FieldOption", "Option")]
    [InlineData("FieldVisibilityRule", "VisibilityRule")]
    public void PartFor_ShouldNameTheConceptAnAdminRecognises(string entityType, string expected)
    {
        FieldHistoryClassifier.PartFor(entityType).Should().Be(expected);
    }

    [Fact]
    public void PartFor_ShouldEchoAnUnknownTypeRatherThanHideIt()
    {
        FieldHistoryClassifier.PartFor("SomethingElse").Should().Be("SomethingElse");
        FieldHistoryClassifier.PartFor(null).Should().Be("Unknown");
    }

    [Fact]
    public void ParseChangedProperties_ShouldSplitTheCommaJoinedColumn()
    {
        // The writer joins with ", " -- string.Join(", ", changedList).
        FieldHistoryClassifier
            .ParseChangedProperties("LabelEn, LabelAr, SortOrder")
            .Should()
            .BeEquivalentTo(new[] { "LabelEn", "LabelAr", "SortOrder" });
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(",")]
    [InlineData(", ,")]
    public void ParseChangedProperties_ShouldYieldNothingForABlankOrSeparatorOnlyColumn(string? raw)
    {
        // Otherwise a trailing separator renders an empty chip in the UI, which reads as a property
        // with no name.
        FieldHistoryClassifier.ParseChangedProperties(raw).Should().BeEmpty();
    }
}
