using AstraFlow.Assertions;
using CustomFields.Application.Tests.TestSupport;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Infrastructure.Persistence.Repositories;

namespace CustomFields.Application.Tests.Repositories;

/// <summary>
/// Repository tests for row 5.3's rule lookup.
///
/// The tenant-scoping test below is the reason this file exists. Row 5.3's rule reads deliberately do
/// NOT copy the sibling <c>FieldVersionRepository</c>, which uses <c>AsNoTrackingIgnoreFilters()</c> and
/// therefore discards the tenant filter (ruling R2c). Copying that pattern would apply one tenant's rule
/// to another tenant, and that failure is **invisible in any single-tenant test** — so it gets a
/// multi-tenant one.
///
/// These run against the real <c>CustomFieldsDbContext</c> on EF's in-memory provider, so the ambient
/// filter from <c>BaseDbContext.ApplyTenantFilters</c> is genuinely exercised rather than mocked.
/// </summary>
public class FieldVisibilityRuleRepositoryTests
{
    private static readonly Guid TenantId = Guid.NewGuid();
    private static readonly Guid OtherTenantId = Guid.NewGuid();
    private static readonly Guid VersionId = Guid.NewGuid();
    private static readonly Guid OtherVersionId = Guid.NewGuid();

    private static FieldVisibilityRule Rule(
        Guid? tenantId,
        Guid versionId,
        int priority = 0,
        Guid? id = null,
        bool isDeleted = false
    ) =>
        new()
        {
            Id = id ?? Guid.NewGuid(),
            TenantId = tenantId,
            FieldVersionId = versionId,
            RuleType = FieldVisibilityRuleType.Context,
            ExpressionJson =
                """{"version":1,"visibleWhen":{"fieldKey":"a","operator":"isEmpty"}}""",
            Priority = priority,
            IsDeleted = isDeleted,
        };

    [Fact]
    public async Task GetByVersionIdsAsync_ShouldReturnOwnTenantAndGlobalRules_ButNeverAnotherTenants()
    {
        // THE CROSS-TENANT TEST (ruling R2c). A rule authored by another tenant against the SAME
        // version -- which happens whenever the field is a platform-global one -- must not come back.
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var repo = new FieldVisibilityRuleRepository(context);

        var globalRule = Rule(tenantId: null, VersionId);
        var ownRule = Rule(TenantId, VersionId);
        var foreignRule = Rule(OtherTenantId, VersionId);
        await repo.AddAsync(globalRule);
        await repo.AddAsync(ownRule);
        await repo.AddAsync(foreignRule);
        await context.SaveChangesAsync();

        var result = await repo.GetByVersionIdsAsync([VersionId]);

        result
            .Select(r => r.Id)
            .Should()
            .BeEquivalentTo(
                [globalRule.Id, ownRule.Id],
                options => options.IgnoringCollectionOrder()
            );
        result.Should().NotContain(r => r.Id == foreignRule.Id);
    }

    [Fact]
    public async Task GetByVersionIdsAsync_ShouldExcludeSoftDeletedRules()
    {
        // There is no global soft-delete query filter in this codebase (Oracle boolean-filter
        // limitation), so IsDeleted is filtered explicitly by the base repository's helpers. This pins
        // that the chosen helper actually applies it.
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var repo = new FieldVisibilityRuleRepository(context);

        var live = Rule(TenantId, VersionId);
        var deleted = Rule(TenantId, VersionId, isDeleted: true);
        await repo.AddAsync(live);
        await repo.AddAsync(deleted);
        await context.SaveChangesAsync();

        var result = await repo.GetByVersionIdsAsync([VersionId]);

        result.Select(r => r.Id).Should().Equal(live.Id);
    }

    [Fact]
    public async Task GetByVersionIdsAsync_ShouldOnlyReturnRulesForTheRequestedVersions()
    {
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var repo = new FieldVisibilityRuleRepository(context);

        var wanted = Rule(TenantId, VersionId);
        var unwanted = Rule(TenantId, OtherVersionId);
        await repo.AddAsync(wanted);
        await repo.AddAsync(unwanted);
        await context.SaveChangesAsync();

        var result = await repo.GetByVersionIdsAsync([VersionId]);

        result.Select(r => r.Id).Should().Equal(wanted.Id);
    }

    [Fact]
    public async Task GetByVersionIdsAsync_ShouldOrderByPriorityThenId()
    {
        // Priority is a plain int with no uniqueness constraint, so it is not a total order on its own.
        // Without the Id tie-break, two rules sharing a priority come back in provider order and the
        // evaluator's diagnostics become unstable across identical requests.
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var repo = new FieldVisibilityRuleRepository(context);

        var lowId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var midId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var lastId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        // Inserted deliberately out of order, and the two priority-1 rules differ only by id.
        await repo.AddAsync(Rule(TenantId, VersionId, priority: 5, id: lastId));
        await repo.AddAsync(Rule(TenantId, VersionId, priority: 1, id: midId));
        await repo.AddAsync(Rule(TenantId, VersionId, priority: 1, id: lowId));
        await context.SaveChangesAsync();

        var result = await repo.GetByVersionIdsAsync([VersionId]);

        result.Select(r => (r.Priority, r.Id)).Should().BeInAscendingOrder();
        result.First().Id.Should().Be(lowId);
    }

    [Fact]
    public async Task GetByVersionIdsAsync_ShouldReturnEmpty_ForAnEmptyOrNullIdSet()
    {
        // Short-circuited before touching the provider: an empty Contains() is a syntax error on some
        // providers and a degenerate scan on others, and "no rules at all" is the common case.
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var repo = new FieldVisibilityRuleRepository(context);
        await repo.AddAsync(Rule(TenantId, VersionId));
        await context.SaveChangesAsync();

        (await repo.GetByVersionIdsAsync([])).Should().BeEmpty();
        (await repo.GetByVersionIdsAsync(null!)).Should().BeEmpty();
    }

    [Fact]
    public async Task GetByVersionIdAsync_ShouldAlsoBeTenantScoped()
    {
        // The single-version overload serves the configuration surface. It must not be the loose one.
        await using var context = CustomFieldsTestDbContextFactory.Create(TenantId);
        var repo = new FieldVisibilityRuleRepository(context);

        var ownRule = Rule(TenantId, VersionId);
        var foreignRule = Rule(OtherTenantId, VersionId);
        await repo.AddAsync(ownRule);
        await repo.AddAsync(foreignRule);
        await context.SaveChangesAsync();

        var result = await repo.GetByVersionIdAsync(VersionId);

        result.Select(r => r.Id).Should().Equal(ownRule.Id);
    }

    [Fact]
    public async Task GetByVersionIdsAsync_ShouldSeeOnlyGlobalRules_ForAPlatformCallerWithNoTenantContext()
    {
        // Pins the filter's shape in the OTHER direction, and pins the counter-intuitive half of it.
        // The filter is `TenantId == null || TenantId == CurrentTenantId`, so when CurrentTenantId is
        // itself null both sides collapse to "global only" -- BaseDbContext.cs:311-312 says exactly
        // this: "System admins without drill-down context see only TenantId=null data."
        //
        // Asserted because the intuitive expectation is the opposite (a platform admin sees
        // everything), and a future reader debugging "why can't I see the tenant's rule" needs this
        // written down. Seeing a tenant's rules requires drill-down context (the X-Tenant-Context
        // header), which makes CurrentTenantId return that tenant.
        await using var context = CustomFieldsTestDbContextFactory.Create(tenantId: null);
        var repo = new FieldVisibilityRuleRepository(context);

        var globalRule = Rule(tenantId: null, VersionId);
        await repo.AddAsync(globalRule);
        await repo.AddAsync(Rule(TenantId, VersionId));
        await context.SaveChangesAsync();

        var result = await repo.GetByVersionIdsAsync([VersionId]);

        result.Select(r => r.Id).Should().Equal(globalRule.Id);
    }
}
