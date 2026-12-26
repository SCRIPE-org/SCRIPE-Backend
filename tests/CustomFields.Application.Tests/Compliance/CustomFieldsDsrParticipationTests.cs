using Core.Application.Abstractions.Compliance;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Compliance;
using CustomFields.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace CustomFields.Application.Tests.Compliance;

/// <summary>
/// CustomFields' DSR participation — finding F-5.
///
/// THE GAP THESE TESTS CLOSE
/// -------------------------
/// This module registered no <see cref="IUserDataProvider"/> and no <see cref="IUserDataAnonymizer"/>.
/// <c>DsrExecutionJob</c> fans out over the registered providers, so a data-subject ACCESS request
/// returned nothing from custom fields, and an ERASURE request left every value row in place — while
/// the DSR machinery reported success. In a product whose extensible entity types include people and
/// whose value types include free-text notes, that meant an erasure request could complete with the
/// subject's notes still stored.
///
/// WHAT IS AND IS NOT VERIFIABLE HERE
/// ----------------------------------
/// The export path is exercised end to end against the real EF configuration. The ERASURE path is
/// not: it uses <c>ExecuteDeleteAsync</c>, which EF's in-memory provider does not implement at all,
/// so it needs a relational provider. That proof lives in
/// <c>CustomFieldsErasureIntegrationTests</c> and runs only where Docker is available — the same
/// verification ceiling already recorded for this programme. What IS asserted here is everything
/// about the erasure contract that does not require executing the delete.
/// </summary>
public sealed class CustomFieldsDsrParticipationTests
{
    private static readonly Guid SubjectId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtherSubjectId = Guid.Parse(
        "22222222-2222-2222-2222-222222222222"
    );
    private static readonly Guid TenantId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid FieldId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid VersionId = Guid.Parse("55555555-5555-5555-5555-555555555555");

    /// <summary>
    /// A context with one value for the subject, one for a different subject, and one soft-deleted —
    /// so isolation and the soft-delete exclusion are both provable.
    /// </summary>
    private static CustomFieldsDbContext Seeded()
    {
        var db = TestSupport.CustomFieldsTestDbContextFactory.Create(TenantId);

        db.CustomFields.Add(
            new CustomField
            {
                Id = FieldId,
                TenantId = TenantId,
                EntityTypeKey = "identity.customer-account",
                Key = "medical_note",
                LabelEn = "Medical note",
                LabelAr = "ملاحظة طبية",
                ValueType = CustomFieldValueType.LongText,
            }
        );

        db.EntityFieldValues.AddRange(
            new EntityFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                EntityTypeKey = "identity.customer-account",
                OwnerEntityId = SubjectId,
                FieldDefinitionId = FieldId,
                FieldVersionId = VersionId,
                ValueLongText = "Allergic to penicillin",
            },
            new EntityFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                EntityTypeKey = "identity.customer-account",
                OwnerEntityId = OtherSubjectId,
                FieldDefinitionId = FieldId,
                FieldVersionId = VersionId,
                ValueLongText = "SOMEONE ELSE'S NOTE",
            },
            new EntityFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                EntityTypeKey = "identity.customer-account",
                OwnerEntityId = SubjectId,
                FieldDefinitionId = FieldId,
                FieldVersionId = VersionId,
                ValueLongText = "already deleted",
                IsDeleted = true,
            }
        );

        db.CustomFieldValues.Add(
            new CustomFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                EntityTypeKey = "identity.customer-account",
                OwnerEntityId = SubjectId,
                CustomFieldId = FieldId,
                ValueText = "legacy note",
            }
        );

        db.SaveChanges();
        return db;
    }

    private static CustomFieldsUserDataProvider Provider(CustomFieldsDbContext db) =>
        new(db, NullLogger<CustomFieldsUserDataProvider>.Instance);

    private static CustomFieldsUserDataAnonymizer Anonymizer(CustomFieldsDbContext db) =>
        new(db, NullLogger<CustomFieldsUserDataAnonymizer>.Instance);

    // ── Registration ────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void BothParticipants_ShouldReportTheSameModuleName()
    {
        // DsrModuleExecution is keyed by module name, so a mismatch between the two would record the
        // export and the erasure as two different modules and break per-module resume.
        using var db = Seeded();

        Provider(db).ModuleName.Should().Be("CustomFields");
        Anonymizer(db).ModuleName.Should().Be(Provider(db).ModuleName);
    }

    // ── Export ──────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Export_ShouldReturnTheSubjectsValues()
    {
        using var db = Seeded();

        var section = await Provider(db)
            .ExportUserDataAsync(SubjectId, SubjectType.CustomerAccount, TenantId);

        section.ModuleName.Should().Be("CustomFields");
        section.Data.Should().ContainKey("values");
        section
            .Data["values"]
            .Should()
            .BeAssignableToAndWhich<System.Collections.ICollection>()
            .Which.Count.Should()
            .Be(1, "one live value belongs to this subject");
    }

    [Fact]
    public async Task Export_ShouldNotLeakAnotherSubjectsValues()
    {
        // The whole point of a DSR export is that it contains exactly one person's data. A filter
        // mistake here hands one data subject another's medical notes.
        using var db = Seeded();

        var section = await Provider(db)
            .ExportUserDataAsync(SubjectId, SubjectType.CustomerAccount, TenantId);
        var json = System.Text.Json.JsonSerializer.Serialize(section.Data);

        json.Should().NotContain("SOMEONE ELSE'S NOTE");
        json.Should().Contain("Allergic to penicillin");
    }

    [Fact]
    public async Task Export_ShouldExcludeSoftDeletedValues()
    // A soft-deleted value is not data the product still holds about the subject in any
    // meaningful sense, and including it would make an export disagree with every read path.
    {
        using var db = Seeded();

        var section = await Provider(db)
            .ExportUserDataAsync(SubjectId, SubjectType.CustomerAccount, TenantId);
        var json = System.Text.Json.JsonSerializer.Serialize(section.Data);

        json.Should().NotContain("already deleted");
    }

    [Fact]
    public async Task Export_ShouldIncludeTheLegacyTableSeparately()
    {
        // Both value tables are still dual-written. Exporting only the new one would omit data for
        // any definition created before Wave 1's twin backfill.
        using var db = Seeded();

        var section = await Provider(db)
            .ExportUserDataAsync(SubjectId, SubjectType.CustomerAccount, TenantId);

        section.Data.Should().ContainKey("legacyValues");
        System
            .Text.Json.JsonSerializer.Serialize(section.Data["legacyValues"])
            .Should()
            .Contain("legacy note");
    }

    [Fact]
    public async Task Export_ShouldResolveFieldLabels_NotJustGuids()
    {
        // A dictionary of Guid -> value is a technically complete answer and useless to the person
        // receiving it.
        using var db = Seeded();

        var section = await Provider(db)
            .ExportUserDataAsync(SubjectId, SubjectType.CustomerAccount, TenantId);

        System
            .Text.Json.JsonSerializer.Serialize(section.Data["fieldLabels"])
            .Should()
            .Contain("Medical note");
    }

    [Fact]
    public async Task Export_ShouldDeclareItsCoverage()
    {
        // THE HONESTY ASSERTION. A subject id matches an OwnerEntityId only for entity types that ARE
        // the subject (identity.customer-account, identity.admin). Values on person-like records owned by other
        // modules are not resolvable from here without prerequisite P-1's cross-module contract, and
        // an export that omits them silently is the failure mode this whole finding is about.
        using var db = Seeded();

        var section = await Provider(db)
            .ExportUserDataAsync(SubjectId, SubjectType.CustomerAccount, TenantId);

        section.Data.Should().ContainKey("coverage");
        section
            .Data["coverage"]
            .Should()
            .BeOfTypeAndWhich<string>()
            .Which.Should()
            .NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Export_ShouldReturnAnEmptyButWellFormedSectionForAnUnknownSubject()
    {
        // Must not throw, and must still carry the coverage note -- "we found nothing" and "we did not
        // look everywhere" are different statements and a subject is entitled to both.
        using var db = Seeded();

        var section = await Provider(db)
            .ExportUserDataAsync(Guid.NewGuid(), SubjectType.CustomerAccount, TenantId);

        section.Data.Should().ContainKey("coverage");
        section
            .Data["values"]
            .Should()
            .BeAssignableToAndWhich<System.Collections.ICollection>()
            .Which.Count.Should()
            .Be(0);
    }

    [Fact]
    public async Task Export_ShouldWorkWithNoTenantContext()
    {
        // A DSR runs in a background job with no tenant context, so the ambient tenant filter would
        // return nothing unless it is bypassed. This is the test that catches a regression to a
        // filtered query -- which would produce a silently empty, entirely plausible export.
        using var db = TestSupport.CustomFieldsTestDbContextFactory.Create(
            tenantId: null,
            databaseName: "dsr-no-tenant"
        );
        db.EntityFieldValues.Add(
            new EntityFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                EntityTypeKey = "identity.customer-account",
                OwnerEntityId = SubjectId,
                FieldDefinitionId = FieldId,
                FieldVersionId = VersionId,
                ValueLongText = "tenant-owned note",
            }
        );
        await db.SaveChangesAsync();

        var section = await Provider(db)
            .ExportUserDataAsync(SubjectId, SubjectType.CustomerAccount, TenantId);

        System
            .Text.Json.JsonSerializer.Serialize(section.Data["values"])
            .Should()
            .Contain("tenant-owned note");
    }

    // ── Erasure: the parts provable without executing the delete ────────────────────────────────

    [Fact]
    public async Task Erasure_ShouldDeclineEveryRetentionCategory_WithAReason()
    {
        // Declined rather than answered with a zero. That ambiguity is exactly what let two dead
        // branches (F-1) and one fabricated count (F-2) survive elsewhere in this subsystem.
        using var db = Seeded();

        foreach (
            var category in new[] { "UserProfile", "AuditLogs", "ConsentRecords", "NotACategory" }
        )
        {
            var outcome = await Anonymizer(db)
                .EnforceRetentionPolicyAsync(TenantId, category, 30, "Anonymize");

            outcome.Handled.Should().BeFalse();
            outcome.RecordsProcessed.Should().Be(0);
            outcome.NotHandledReason.Should().NotBeNullOrWhiteSpace();
            outcome.NotHandledReason.Should().Contain(category);
        }
    }

    [Fact]
    public async Task Erasure_ShouldReportFailure_RatherThanClaimSuccess_WhenTheDeleteCannotRun()
    {
        // EF's in-memory provider cannot execute ExecuteDeleteAsync, which makes it a stand-in for any
        // failure of the delete. The assertion is that a failed erasure reports Success: false --
        // returning a count while nothing was deleted is the exact shape of finding F-2, and for an
        // erasure request it would mean telling a data subject their data was removed when it was not.
        using var db = Seeded();

        var result = await Anonymizer(db)
            .AnonymizeUserDataAsync(
                SubjectId,
                SubjectType.CustomerAccount,
                "ANONYMIZED-token",
                TenantId
            );

        result.Success.Should().BeFalse();
        result.FieldsAnonymized.Should().Be(0);
        result.Error.Should().NotBeNullOrWhiteSpace();
    }
}
