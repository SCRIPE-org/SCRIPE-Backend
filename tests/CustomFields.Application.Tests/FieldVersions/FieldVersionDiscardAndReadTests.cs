using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.FieldVersions;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence;
using CustomFields.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace CustomFields.Application.Tests.FieldVersions;

/// <summary>
/// P-10, the two verbs the lifecycle was missing: discarding a draft, and reading the chain.
///
/// <para>
/// WHAT WAS BROKEN. Create allowed one draft per definition and refused a second with "publish or
/// discard it first". Nothing could discard. Nothing could edit a draft either — every write path
/// resolves the Published version — so the first draft an admin created was permanent, useless, and
/// blocked every future draft of that field. The refusal named a remedy that did not exist.
/// </para>
///
/// <para>
/// THE PROPERTY THAT MATTERS MOST HERE IS NOT "DISCARD WORKS". It is that discarding leaves the version
/// chain in a state the NEXT draft can extend. The obvious implementation — soft-delete the row — gets
/// the status checks right and the numbering wrong: <c>Repository.AsNoTrackingIgnoreFilters()</c> is
/// <c>DbSet.IgnoreQueryFilters().Where(e =&gt; !e.IsDeleted)</c>, so a soft-deleted draft disappears from
/// the <c>Max(VersionNumber) + 1</c> calculation while the unique index on
/// <c>(FieldDefinitionId, VersionNumber)</c> — which carries no <c>IsDeleted</c> filter — still holds
/// it. The following draft then claims a number the index already contains.
/// </para>
///
/// <para>
/// That is why <see cref="A_discarded_version_number_is_not_reused"/> asserts the NUMBER rather than an
/// exception. The in-memory provider does not enforce unique indexes, so the collision is invisible
/// here and fatal on every real provider; pinning the number catches it in the one place it is
/// observable. Verified by writing the soft-delete version and watching that test fail.
/// </para>
///
/// <para>
/// The publish-side property is asserted too, and it holds for both implementations — the status filter
/// and the soft-delete predicate each exclude the row. It is kept because it is the consequence a
/// reader will worry about, and it should be pinned rather than argued.
/// </para>
///
/// <para>
/// A SEPARATE FIXTURE FROM <see cref="FieldVersionPublishTests"/> rather than an extraction. That file
/// holds the rule-loss backstop, which is the module's most consequential guard; the duplicated
/// scaffolding here is cheaper than restructuring it, and these tests exercise different handlers.
/// </para>
///
/// <para>
/// Driven against a real DbContext with real repositories and a committing unit of work, with a FRESH
/// context per handler invocation — mirroring production, where each command runs in its own DI scope.
/// Sharing one context lets a second handler throw on attaching an id an earlier one already tracks, a
/// failure production cannot have.
/// </para>
/// </summary>
public class FieldVersionDiscardAndReadTests
{
    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid OtherTenantId = Guid.NewGuid();
    private const string EncryptedFieldId = "encrypted-field-id";

    private readonly string _dbName = Guid.NewGuid().ToString("N");

    private CustomFieldsDbContext NewDb() =>
        TestSupport.CustomFieldsTestDbContextFactory.Create(TenantId, _dbName);

    private readonly CustomFieldsDbContext _db;

    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();

    private readonly Guid _fieldId = Guid.NewGuid();
    private readonly Guid _twinId = Guid.NewGuid();

    public FieldVersionDiscardAndReadTests()
    {
        _db = NewDb();
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.TenantId.Returns(TenantId);
        _enc.TryDecrypt(EncryptedFieldId).Returns(_fieldId);
        // Encryption is the identity function on the string form here, so a test can assert against a
        // raw id without the encrypted value being a meaningless substitute default.
        _enc.Encrypt(Arg.Any<Guid>()).Returns(call => call.Arg<Guid>().ToString());
        _clock.UtcNow.Returns(new DateTime(2026, 8, 22, 12, 0, 0, DateTimeKind.Utc));
    }

    private sealed class RealUnitOfWork(CustomFieldsDbContext db) : ICustomFieldsUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken ct = default) =>
            db.SaveChangesAsync(ct);

        public Task BeginTransactionAsync(CancellationToken ct = default) => Task.CompletedTask;

        public Task BeginTransactionAsync(
            System.Data.IsolationLevel l,
            CancellationToken ct = default
        ) => Task.CompletedTask;

        public Task CommitTransactionAsync(CancellationToken ct = default) => Task.CompletedTask;

        public Task RollbackTransactionAsync(CancellationToken ct = default) => Task.CompletedTask;

        public Task ExecuteInTransactionAsync(
            Func<CancellationToken, Task> op,
            CancellationToken ct = default
        ) => op(ct);

        public Task<T> ExecuteInTransactionAsync<T>(
            Func<CancellationToken, Task<T>> op,
            CancellationToken ct = default
        ) => op(ct);

        public void Dispose() { }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        public bool IsUniqueConstraintViolation(Exception exception) =>
            new CustomFields.Infrastructure.Persistence.CustomFieldsUnitOfWork(
                db
            ).IsUniqueConstraintViolation(exception);

        public bool IsConcurrencyConflict(Exception exception) =>
            new CustomFields.Infrastructure.Persistence.CustomFieldsUnitOfWork(
                db
            ).IsConcurrencyConflict(exception);
    }

    private CreateFieldVersionDraftCommandHandler Draft()
    {
        var db = NewDb();
        return new(
            new CustomFieldRepository(db),
            new FieldDefinitionRepository(db),
            new FieldVersionRepository(db),
            new FieldOptionRepository(db),
            new FieldVisibilityRuleRepository(db),
            new RealUnitOfWork(db),
            _enc,
            _currentUser,
            NullLogger<CreateFieldVersionDraftCommandHandler>.Instance,
            Substitute.For<ILocalizer>()
        );
    }

    private DiscardFieldVersionDraftCommandHandler Discard()
    {
        var db = NewDb();
        return new(
            new CustomFieldRepository(db),
            new FieldDefinitionRepository(db),
            new FieldVersionRepository(db),
            new FieldOptionRepository(db),
            new FieldVisibilityRuleRepository(db),
            new RealUnitOfWork(db),
            _enc,
            _currentUser,
            NullLogger<DiscardFieldVersionDraftCommandHandler>.Instance,
            Substitute.For<ILocalizer>()
        );
    }

    private PublishFieldVersionCommandHandler Publish()
    {
        var db = NewDb();
        return new(
            new CustomFieldRepository(db),
            new FieldDefinitionRepository(db),
            new FieldVersionRepository(db),
            new FieldVisibilityRuleRepository(db),
            new RealUnitOfWork(db),
            _enc,
            _currentUser,
            _clock,
            NullLogger<PublishFieldVersionCommandHandler>.Instance,
            Substitute.For<ILocalizer>()
        );
    }

    private GetFieldVersionsQueryHandler Read()
    {
        var db = NewDb();
        return new(
            new CustomFieldRepository(db),
            new FieldDefinitionRepository(db),
            new FieldVersionRepository(db),
            new FieldOptionRepository(db),
            new FieldVisibilityRuleRepository(db),
            _enc,
            _currentUser,
            Substitute.For<ILocalizer>()
        );
    }

    private FieldVersion Seed(Guid? fieldTenant = null)
    {
        _db.CustomFields.Add(
            new CustomField
            {
                Id = _fieldId,
                TenantId = fieldTenant,
                EntityTypeKey = "contacts.person",
                Key = "note",
                LabelEn = "Note",
                ValueType = CustomFieldValueType.Select,
                // Scope contract is fail-closed since CorrectCustomFieldScopeSemantics: a
                // platform-owned fixture must say GLOBAL explicitly or the tenant-filtered
                // handler reads can no longer see it.
                IsGloballyAvailable = fieldTenant == null,
            }
        );
        _db.FieldDefinitions.Add(
            new FieldDefinition
            {
                Id = _twinId,
                TenantId = fieldTenant,
                EntityTypeKey = "contacts.person",
                StableKey = "note",
                LabelEn = "Note",
            }
        );
        var v1 = new FieldVersion
        {
            Id = Guid.NewGuid(),
            TenantId = fieldTenant,
            FieldDefinitionId = _twinId,
            VersionNumber = 1,
            ValueType = CustomFieldValueType.Select,
            Status = FieldVersionStatus.Published,
        };
        _db.FieldVersions.Add(v1);
        _db.SaveChanges();
        return v1;
    }

    private void SeedRule(Guid versionId, Guid? tenantId, int priority = 0)
    {
        _db.FieldVisibilityRules.Add(
            new FieldVisibilityRule
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                FieldVersionId = versionId,
                RuleType = FieldVisibilityRuleType.Permission,
                ExpressionJson = """{"op":"eq","field":"x","value":"1"}""",
                Priority = priority,
            }
        );
        _db.SaveChanges();
    }

    private void SeedOption(Guid versionId, Guid? tenantId, string key)
    {
        _db.FieldOptions.Add(
            new FieldOption
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                FieldVersionId = versionId,
                Key = key,
                LabelEn = key,
                Status = FieldOptionStatus.Active,
            }
        );
        _db.SaveChanges();
    }

    private static CreateFieldVersionDraftCommand DraftCmd() => new(EncryptedFieldId);

    private static DiscardFieldVersionDraftCommand DiscardCmd() => new(EncryptedFieldId);

    private static PublishFieldVersionCommand PublishCmd() => new(EncryptedFieldId);

    private static GetFieldVersionsQuery ReadQuery() => new(EncryptedFieldId);

    // ── Discard: the dead end it closes ─────────────────────────────────────────────────────

    [Fact]
    public async Task Discarding_a_draft_unblocks_creating_another_one()
    {
        // The whole reason this handler exists. Before it, this second Draft() call was permanently a
        // 409 and there was no action an admin could take to change that.
        Seed(TenantId);
        var first = await Draft().Handle(DraftCmd(), default);
        first.IsSuccess.Should().BeTrue();

        var blocked = await Draft().Handle(DraftCmd(), default);
        blocked.IsSuccess.Should().BeFalse();

        var discarded = await Discard().Handle(DiscardCmd(), default);
        discarded.IsSuccess.Should().BeTrue();

        var second = await Draft().Handle(DraftCmd(), default);
        second.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task A_discarded_draft_can_NEVER_be_published()
    {
        // PublishFieldVersionCommandHandler selects its target with Status == Draft, so archiving the
        // row takes it out of reach. Pinned rather than argued: this is the consequence a reader worries
        // about first, and the publish handler is free to change how it finds its draft.
        Seed(TenantId);
        var draft = await Draft().Handle(DraftCmd(), default);
        draft.IsSuccess.Should().BeTrue();

        await Discard().Handle(DiscardCmd(), default);

        var publish = await Publish().Handle(PublishCmd(), default);

        publish.IsSuccess.Should().BeFalse();

        var stillPublished = await _db
            .FieldVersions.IgnoreQueryFilters()
            .Where(v => v.FieldDefinitionId == _twinId && v.Status == FieldVersionStatus.Published)
            .Select(v => v.VersionNumber)
            .ToListAsync();
        stillPublished.Should().BeEquivalentTo([1], "v1 is still the live schema");
    }

    [Fact]
    public async Task A_discarded_draft_becomes_Archived_rather_than_deleted()
    {
        Seed(TenantId);
        var draft = await Draft().Handle(DraftCmd(), default);

        await Discard().Handle(DiscardCmd(), default);

        var row = await _db
            .FieldVersions.IgnoreQueryFilters()
            .SingleAsync(v => v.Id == draft.Value!.DraftVersionId);

        row.Status.Should().Be(FieldVersionStatus.Archived);
        row.IsDeleted.Should().BeFalse();
        row.PublishedAtUtc.Should().BeNull();
    }

    [Fact]
    public async Task A_discarded_version_number_is_not_reused()
    {
        // The load-bearing assertion of this file — see the class comment. A soft-delete discard makes
        // the second draft claim 2 again, which the unique index on (FieldDefinitionId, VersionNumber)
        // already holds. Also the reason version numbers stay unambiguous in logs and in the audit
        // trail: two different schemas must never share one.
        Seed(TenantId);
        var first = await Draft().Handle(DraftCmd(), default);
        first.Value!.VersionNumber.Should().Be(2);

        await Discard().Handle(DiscardCmd(), default);

        var second = await Draft().Handle(DraftCmd(), default);

        second
            .Value!.VersionNumber.Should()
            .Be(3, "one past the HIGHEST that exists, archived included");
    }

    [Fact]
    public async Task Discarding_retains_the_drafts_options_and_rules_rather_than_deleting_them()
    {
        // Retained deliberately: the clone carried rules across tenants, so what was abandoned is worth
        // being able to answer later. They are inert because rule loading resolves only the Published
        // version.
        var v1 = Seed(fieldTenant: null);
        SeedRule(v1.Id, TenantId);
        SeedRule(v1.Id, OtherTenantId);
        SeedOption(v1.Id, null, "a");

        var draft = await Draft().Handle(DraftCmd(), default);
        var draftId = draft.Value!.DraftVersionId;

        var result = await Discard().Handle(DiscardCmd(), default);

        result
            .Value!.RulesRetained.Should()
            .Be(2, "counted across every tenant, like the clone was");
        result.Value.OptionsRetained.Should().Be(1);

        var rulesLeft = await _db
            .FieldVisibilityRules.IgnoreQueryFilters()
            .CountAsync(r => r.FieldVersionId == draftId);
        var optionsLeft = await _db
            .FieldOptions.IgnoreQueryFilters()
            .CountAsync(o => o.FieldVersionId == draftId);

        rulesLeft.Should().Be(2);
        optionsLeft.Should().Be(1);
    }

    [Fact]
    public async Task Discarding_when_there_is_no_draft_is_refused_rather_than_silently_succeeding()
    {
        // "There was nothing to discard" and "your draft is gone" are different answers. An admin who
        // believes they have a draft needs to be told they do not.
        Seed(TenantId);

        var result = await Discard().Handle(DiscardCmd(), default);

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task A_non_super_admin_cannot_discard_a_draft()
    {
        // Matching create and publish. A draft on a platform-owned field holds every tenant's rules, so
        // abandoning it is as cross-tenant an act as minting it.
        Seed(TenantId);
        await Draft().Handle(DraftCmd(), default);
        _currentUser.IsSuperAdmin.Returns(false);

        var result = await Discard().Handle(DiscardCmd(), default);

        result.IsSuccess.Should().BeFalse();

        var stillDraft = await _db
            .FieldVersions.IgnoreQueryFilters()
            .CountAsync(v =>
                v.FieldDefinitionId == _twinId && v.Status == FieldVersionStatus.Draft
            );
        stillDraft.Should().Be(1, "the refusal must not have half-applied");
    }

    [Fact]
    public async Task Discarding_twice_is_refused_the_second_time()
    {
        Seed(TenantId);
        await Draft().Handle(DraftCmd(), default);

        (await Discard().Handle(DiscardCmd(), default)).IsSuccess.Should().BeTrue();
        (await Discard().Handle(DiscardCmd(), default)).IsSuccess.Should().BeFalse();
    }

    // ── Reading the chain ───────────────────────────────────────────────────────────────────

    [Fact]
    public async Task The_chain_reports_the_draft_that_blocks_a_second_one()
    {
        // The read exists so a client can predict the create handler's refusal instead of discovering
        // it. HasDraft is computed with the handler's own predicate for exactly that reason.
        Seed(TenantId);
        (await Read().Handle(ReadQuery(), default)).Value!.HasDraft.Should().BeFalse();

        await Draft().Handle(DraftCmd(), default);

        var after = await Read().Handle(ReadQuery(), default);
        after.Value!.HasDraft.Should().BeTrue();
    }

    [Fact]
    public async Task The_chain_is_ordered_newest_first_by_version_number()
    {
        // By number, not by a date: PublishedAtUtc is null on a draft, so a date sort would put the
        // newest version last or throw the ordering away entirely.
        Seed(TenantId);
        await Draft().Handle(DraftCmd(), default);

        var chain = await Read().Handle(ReadQuery(), default);

        chain.Value!.Versions.Select(v => v.VersionNumber).Should().ContainInOrder(2, 1);
    }

    [Fact]
    public async Task The_chain_still_shows_a_discarded_draft_so_the_gap_in_numbers_is_explainable()
    {
        Seed(TenantId);
        await Draft().Handle(DraftCmd(), default);
        await Discard().Handle(DiscardCmd(), default);
        await Draft().Handle(DraftCmd(), default);

        var chain = await Read().Handle(ReadQuery(), default);

        var byNumber = chain.Value!.Versions.ToDictionary(v => v.VersionNumber, v => v.Status);
        byNumber[1].Should().Be(FieldVersionStatus.Published);
        byNumber[2]
            .Should()
            .Be(FieldVersionStatus.Archived, "the discarded draft is still reported");
        byNumber[3].Should().Be(FieldVersionStatus.Draft);
    }

    [Fact]
    public async Task The_chain_reports_the_published_version_number_and_not_a_deprecated_one()
    {
        Seed(TenantId);
        await Draft().Handle(DraftCmd(), default);
        await Publish().Handle(PublishCmd(), default);

        var chain = await Read().Handle(ReadQuery(), default);

        chain.Value!.PublishedVersionNumber.Should().Be(2);
        chain
            .Value.Versions.Single(v => v.VersionNumber == 1)
            .Status.Should()
            .Be(FieldVersionStatus.Deprecated);
    }

    [Fact]
    public async Task The_chains_rule_count_is_cross_tenant_so_it_predicts_the_publish_refusal()
    {
        // The publish handler counts rules across every tenant when deciding whether to refuse. A
        // tenant-filtered count here would under-report on platform-owned fields — exactly the fields
        // where the refusal matters — and a client comparing the two counts would predict wrongly.
        var v1 = Seed(fieldTenant: null);
        SeedRule(v1.Id, TenantId);
        SeedRule(v1.Id, OtherTenantId);
        SeedRule(v1.Id, null);

        var chain = await Read().Handle(ReadQuery(), default);

        chain
            .Value!.Versions.Single(v => v.VersionNumber == 1)
            .RuleCount.Should()
            .Be(3, "a filtered count would have found one");
    }

    [Fact]
    public async Task The_chain_counts_options_per_version_and_not_across_the_whole_chain()
    {
        var v1 = Seed(TenantId);
        SeedOption(v1.Id, TenantId, "a");
        SeedOption(v1.Id, TenantId, "b");

        await Draft().Handle(DraftCmd(), default);

        var chain = await Read().Handle(ReadQuery(), default);

        chain.Value!.Versions.Single(v => v.VersionNumber == 1).OptionCount.Should().Be(2);
        chain
            .Value.Versions.Single(v => v.VersionNumber == 2)
            .OptionCount.Should()
            .Be(
                2,
                "the clone carried both forward, and the counts are per version rather than pooled"
            );
    }

    [Fact]
    public async Task A_platform_owned_version_is_flagged_without_disclosing_a_tenant_id()
    {
        Seed(fieldTenant: null);

        var chain = await Read().Handle(ReadQuery(), default);

        chain.Value!.Versions.Should().AllSatisfy(v => v.IsPlatformOwned.Should().BeTrue());
    }

    [Fact]
    public async Task A_field_with_no_definition_twin_reads_as_an_empty_chain_not_an_error()
    {
        // An empty chain, not a missing resource. The create handler refuses the same condition with a
        // conflict because it is being asked to EXTEND a chain, which a reader is not.
        _db.CustomFields.Add(
            new CustomField
            {
                Id = _fieldId,
                TenantId = TenantId,
                EntityTypeKey = "contacts.person",
                Key = "orphan",
                LabelEn = "Orphan",
                ValueType = CustomFieldValueType.Text,
            }
        );
        _db.SaveChanges();

        var chain = await Read().Handle(ReadQuery(), default);

        chain.IsSuccess.Should().BeTrue();
        chain.Value!.Versions.Should().BeEmpty();
        chain.Value.HasDraft.Should().BeFalse();
        chain.Value.PublishedVersionNumber.Should().BeNull();
    }

    [Fact]
    public async Task Reading_a_field_that_does_not_exist_is_a_not_found()
    {
        var chain = await Read().Handle(ReadQuery(), default);

        chain.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task An_unreadable_field_id_is_refused_before_anything_is_queried()
    {
        _enc.TryDecrypt("garbage").Returns((Guid?)null);

        var chain = await Read().Handle(new GetFieldVersionsQuery("garbage"), default);

        chain.IsSuccess.Should().BeFalse();
    }
}
