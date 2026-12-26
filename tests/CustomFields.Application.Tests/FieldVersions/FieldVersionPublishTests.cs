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
/// P-10. The property under test is not "publishing works" — it is that publishing cannot silently
/// disable visibility-rule enforcement.
///
/// <para>
/// The failure being guarded is invisible from the outside: a rule is stored against one concrete
/// version id, enforcement resolves only the currently published version, and zero rules loaded
/// evaluates to <b>nothing hidden</b>. So a publish that drops rules does not error — it turns every
/// conditionally hidden field unconditionally visible and reports success. Several tests here exist for
/// that one sentence.
/// </para>
///
/// <para>
/// Driven against a real DbContext with real repositories and a committing unit of work, so every
/// assertion re-reads the database.
/// </para>
/// </summary>
public class FieldVersionPublishTests
{
    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid OtherTenantId = Guid.NewGuid();
    private const string EncryptedFieldId = "encrypted-field-id";

    /// <summary>
    /// One in-memory database, but a FRESH DbContext per handler invocation.
    ///
    /// <para>
    /// This mirrors production, where each command runs in its own DI scope and therefore its own
    /// context. Sharing one context across two handlers is what a test harness does by accident, and it
    /// produces a failure production cannot have: the repositories here read AsNoTracking and then call
    /// Update to attach, which throws if some earlier handler in the same context already tracks that id.
    /// </para>
    /// </summary>
    private readonly string _dbName = Guid.NewGuid().ToString("N");

    private CustomFieldsDbContext NewDb() =>
        TestSupport.CustomFieldsTestDbContextFactory.Create(TenantId, _dbName);

    private readonly CustomFieldsDbContext _db;

    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();

    private readonly Guid _fieldId = Guid.NewGuid();
    private readonly Guid _twinId = Guid.NewGuid();

    public FieldVersionPublishTests()
    {
        _db = NewDb();
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.TenantId.Returns(TenantId);
        _enc.TryDecrypt(EncryptedFieldId).Returns(_fieldId);
        _clock.UtcNow.Returns(new DateTime(2026, 8, 21, 12, 0, 0, DateTimeKind.Utc));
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

    private static PublishFieldVersionCommand PublishCmd() => new(EncryptedFieldId);

    // ── The carry-forward, which is what makes the fail-open impossible ──────────────────────

    [Fact]
    public async Task A_draft_carries_every_visibility_rule_forward()
    {
        var v1 = Seed(TenantId);
        SeedRule(v1.Id, TenantId);
        SeedRule(v1.Id, TenantId, priority: 1);

        var result = await Draft().Handle(DraftCmd(), default);

        result.IsSuccess.Should().BeTrue();
        result.Value!.RulesCopied.Should().Be(2);

        var onDraft = await _db
            .FieldVisibilityRules.IgnoreQueryFilters()
            .CountAsync(r => r.FieldVersionId == result.Value.DraftVersionId);
        onDraft.Should().Be(2);
    }

    [Fact]
    public async Task A_draft_carries_rules_from_EVERY_tenant_not_just_the_publishers()
    {
        // THE test. A rule's tenant is the tenant that AUTHORED it, so a platform-owned field carries a
        // separate rule set per tenant. A carry-forward reading through the ambient tenant filter would
        // copy only the publishing tenant's and leave every other tenant with a version that has no
        // rules — which evaluates to nothing hidden, so their conditionally hidden fields become
        // unconditionally visible. Silently.
        var v1 = Seed(fieldTenant: null); // platform-owned field
        SeedRule(v1.Id, TenantId); // this tenant authored one
        SeedRule(v1.Id, OtherTenantId); // another tenant authored one
        SeedRule(v1.Id, null); // and a platform-level one

        var result = await Draft().Handle(DraftCmd(), default);

        result.Value!.RulesCopied.Should().Be(3, "a filtered read would have found only one");
        result.Value.TenantsWithRules.Should().Be(3);

        var tenants = await _db
            .FieldVisibilityRules.IgnoreQueryFilters()
            .Where(r => r.FieldVersionId == result.Value.DraftVersionId)
            .Select(r => r.TenantId)
            .ToListAsync();

        tenants
            .Should()
            .BeEquivalentTo([TenantId, OtherTenantId, (Guid?)null], options =>
                options.IgnoringCollectionOrder()
            );
    }

    [Fact]
    public async Task A_draft_carries_options_forward_with_their_provenance()
    {
        var v1 = Seed(TenantId);
        SeedOption(v1.Id, TenantId, "red");
        SeedOption(v1.Id, TenantId, "blue");

        var result = await Draft().Handle(DraftCmd(), default);

        result.Value!.OptionsCopied.Should().Be(2);
        var keys = await _db
            .FieldOptions.IgnoreQueryFilters()
            .Where(o => o.FieldVersionId == result.Value.DraftVersionId)
            .Select(o => o.Key)
            .ToListAsync();
        keys.Should().BeEquivalentTo(["red", "blue"]);
    }

    [Fact]
    public async Task A_draft_takes_the_next_number_past_the_HIGHEST_version_not_the_published_one()
    {
        // A deprecated v3 alongside a published v2 must not mint a second v3 — that collides with the
        // (FieldDefinitionId, VersionNumber) unique index.
        var v1 = Seed(TenantId);
        _db.FieldVersions.Add(
            new FieldVersion
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                FieldDefinitionId = _twinId,
                VersionNumber = 3,
                ValueType = CustomFieldValueType.Select,
                Status = FieldVersionStatus.Deprecated,
            }
        );
        await _db.SaveChangesAsync();

        var result = await Draft().Handle(DraftCmd(), default);

        result.Value!.VersionNumber.Should().Be(4);
    }

    [Fact]
    public async Task Only_one_draft_may_exist_at_a_time()
    {
        Seed(TenantId);
        await Draft().Handle(DraftCmd(), default);

        var second = await Draft().Handle(DraftCmd(), default);

        second.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task A_non_super_admin_cannot_create_a_draft()
    {
        Seed(TenantId);
        _currentUser.IsSuperAdmin.Returns(false);

        (await Draft().Handle(DraftCmd(), default)).IsSuccess.Should().BeFalse();
    }

    // ── Publish ─────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Publishing_promotes_the_draft_and_deprecates_the_incumbent()
    {
        var v1 = Seed(TenantId);
        var draft = await Draft().Handle(DraftCmd(), default);

        var result = await Publish().Handle(PublishCmd(), default);

        result.IsSuccess.Should().BeTrue();
        result.Value!.DeprecatedVersionId.Should().Be(v1.Id);

        // Read back through a FRESH context. The constructor's context still holds the pre-publish
        // instances in its change tracker, so FindAsync there would return the stale state and this
        // assertion would pass or fail on tracker contents rather than on what was persisted.
        using var verify = NewDb();

        var published = await verify.FieldVersions.FindAsync(draft.Value!.DraftVersionId);
        published!.Status.Should().Be(FieldVersionStatus.Published);
        published.PublishedAtUtc.Should().NotBeNull();
        published.PublishedBy.Should().NotBeNull();

        var previous = await verify.FieldVersions.FindAsync(v1.Id);
        previous!
            .Status.Should()
            .Be(
                FieldVersionStatus.Deprecated,
                "Deprecated not Archived: values captured under it stay readable"
            );
    }

    [Fact]
    public async Task Exactly_one_version_is_Published_after_a_publish()
    {
        Seed(TenantId);
        await Draft().Handle(DraftCmd(), default);
        await Publish().Handle(PublishCmd(), default);

        var live = await _db
            .FieldVersions.IgnoreQueryFilters()
            .CountAsync(v =>
                v.FieldDefinitionId == _twinId && v.Status == FieldVersionStatus.Published
            );

        live.Should().Be(1, "the invariant the schema declares and nothing previously upheld");
    }

    [Fact]
    public async Task Publishing_carries_the_rules_through_to_the_live_version()
    {
        // End to end: the rules an admin configured are still enforced after a publish.
        var v1 = Seed(TenantId);
        SeedRule(v1.Id, TenantId);
        SeedRule(v1.Id, OtherTenantId);

        await Draft().Handle(DraftCmd(), default);
        var result = await Publish().Handle(PublishCmd(), default);

        result.Value!.RulesOnPublishedVersion.Should().Be(2);

        var live = await _db
            .FieldVisibilityRules.IgnoreQueryFilters()
            .CountAsync(r => r.FieldVersionId == result.Value.PublishedVersionId);
        live.Should().Be(2);
    }

    // ── The backstop ────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Publishing_a_rule_less_draft_over_a_ruled_version_is_REFUSED()
    {
        // The backstop. Drafts are minted as complete clones so this should be unreachable, but the
        // failure it guards is invisible from outside and "should be unreachable" is exactly the kind of
        // assumption that stops being true.
        var v1 = Seed(TenantId);
        SeedRule(v1.Id, TenantId);

        var draft = await Draft().Handle(DraftCmd(), default);

        // Simulate the rules being lost from the draft by some other path.
        var draftRules = await _db
            .FieldVisibilityRules.IgnoreQueryFilters()
            .Where(r => r.FieldVersionId == draft.Value!.DraftVersionId)
            .ToListAsync();
        _db.FieldVisibilityRules.RemoveRange(draftRules);
        await _db.SaveChangesAsync();

        var result = await Publish().Handle(PublishCmd(), default);

        result.IsSuccess.Should().BeFalse();

        // And nothing moved: the incumbent is still live, so enforcement is intact.
        (await _db.FieldVersions.FindAsync(v1.Id))!
            .Status.Should()
            .Be(FieldVersionStatus.Published);
        (await _db.FieldVersions.FindAsync(draft.Value!.DraftVersionId))!
            .Status.Should()
            .Be(FieldVersionStatus.Draft);
    }

    [Fact]
    public async Task The_backstop_fires_when_the_incumbent_rules_belong_to_ANOTHER_tenant()
    {
        // Found by mutation testing. Making the backstop's incumbent read tenant-filtered survived every
        // other test, because those seed at least one rule owned by the CURRENT tenant, so a filtered
        // read still counted more than zero and the guard still fired.
        //
        // This is the case that breaks: a platform-owned field whose only rules were authored by a
        // DIFFERENT tenant. A filtered read finds nothing, concludes the incumbent has no rules to lose,
        // and lets a rule-less draft publish -- silently ending enforcement for that other tenant, who
        // has no way to notice and did not perform the action.
        var v1 = Seed(fieldTenant: null);
        SeedRule(v1.Id, OtherTenantId);

        var draft = await Draft().Handle(DraftCmd(), default);

        var draftRules = await _db
            .FieldVisibilityRules.IgnoreQueryFilters()
            .Where(r => r.FieldVersionId == draft.Value!.DraftVersionId)
            .ToListAsync();
        _db.FieldVisibilityRules.RemoveRange(draftRules);
        await _db.SaveChangesAsync();

        var result = await Publish().Handle(PublishCmd(), default);

        result.IsSuccess.Should().BeFalse();

        using var verify = NewDb();
        (await verify.FieldVersions.FindAsync(v1.Id))!
            .Status.Should()
            .Be(FieldVersionStatus.Published);
    }

    [Fact]
    public async Task A_rule_less_draft_over_a_rule_less_version_publishes_normally()
    {
        // The backstop must not block a field that legitimately has no rules at all, which is most of
        // them. A guard that refused every publish would be worse than the bug.
        Seed(TenantId);
        await Draft().Handle(DraftCmd(), default);

        (await Publish().Handle(PublishCmd(), default)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Publishing_with_no_draft_is_refused()
    {
        Seed(TenantId);

        (await Publish().Handle(PublishCmd(), default)).IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task A_non_super_admin_cannot_publish()
    {
        Seed(TenantId);
        await Draft().Handle(DraftCmd(), default);
        _currentUser.IsSuperAdmin.Returns(false);

        (await Publish().Handle(PublishCmd(), default)).IsSuccess.Should().BeFalse();
    }
}
