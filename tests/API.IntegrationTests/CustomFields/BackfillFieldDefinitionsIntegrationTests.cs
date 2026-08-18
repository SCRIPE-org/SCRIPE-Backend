using Core.Application.Abstractions;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using CustomFields.Infrastructure.Persistence.Repositories;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace API.IntegrationTests.CustomFields;

[Collection("DatabaseCollection")]
public sealed class BackfillFieldDefinitionsIntegrationTests : BaseIntegrationTest
{
    public BackfillFieldDefinitionsIntegrationTests(TestWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Backfill_ShouldCreateDefinitionVersionAndOptions_ForRealSelectField_AcrossTenants()
    {
        var tenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var globalFieldId = Guid.NewGuid();
        var tenantFieldId = Guid.NewGuid();

        await using (var seedContext = CreateCustomFieldsContext(tenantA))
        {
            seedContext.CustomFields.AddRange(
                new CustomField
                {
                    Id = globalFieldId,
                    TenantId = null, // global row -- D2's NULL-tenant case
                    EntityTypeKey = "party.person",
                    Key = "shirt_size",
                    LabelEn = "Shirt Size",
                    LabelAr = "مقاس القميص",
                    ValueType = CustomFieldValueType.Select,
                    Options = "Small\nMedium\nMedium\nLarge",
                    IsActive = true,
                },
                new CustomField
                {
                    Id = tenantFieldId,
                    TenantId = tenantA,
                    EntityTypeKey = "party.person",
                    Key = "notes",
                    LabelEn = "Notes",
                    ValueType = CustomFieldValueType.Text,
                    IsActive = true,
                });
            await seedContext.SaveChangesAsync();
        }

        var result = await RunBackfillAsync();

        result.SourceFieldsScanned.Should().Be(2);
        result.DefinitionsCreated.Should().Be(2);
        result.DefinitionsFailed.Should().Be(0);
        result.OptionsCreated.Should().Be(4);

        await using var verifyContext = CreateCustomFieldsContext(null);

        var globalDefinition = await verifyContext.FieldDefinitions
            .IgnoreQueryFilters()
            .SingleAsync(d => d.Id == globalFieldId);
        globalDefinition.TenantId.Should().BeNull();
        globalDefinition.StableKey.Should().Be("shirt_size");
        globalDefinition.Status.Should().Be(FieldDefinitionStatus.Published);

        var globalVersion = await verifyContext.FieldVersions
            .IgnoreQueryFilters()
            .SingleAsync(v => v.FieldDefinitionId == globalFieldId);
        globalVersion.ValueType.Should().Be(CustomFieldValueType.Select);
        globalVersion.Status.Should().Be(FieldVersionStatus.Published);

        var globalOptions = await verifyContext.FieldOptions
            .IgnoreQueryFilters()
            .Where(o => o.FieldVersionId == globalVersion.Id)
            .OrderBy(o => o.SortOrder)
            .ToListAsync();
        globalOptions.Select(o => o.Key).Should().Equal("opt-1", "opt-2", "opt-3", "opt-4");
        globalOptions.Select(o => o.LabelEn).Should().Equal("Small", "Medium", "Medium", "Large");

        var tenantDefinition = await verifyContext.FieldDefinitions
            .IgnoreQueryFilters()
            .SingleAsync(d => d.Id == tenantFieldId);
        tenantDefinition.TenantId.Should().Be(tenantA);
    }

    [Fact]
    public async Task Backfill_ShouldBeIdempotent_OnSecondRun()
    {
        var fieldId = Guid.NewGuid();
        await using (var seedContext = CreateCustomFieldsContext(null))
        {
            seedContext.CustomFields.Add(new CustomField
            {
                Id = fieldId,
                TenantId = null,
                EntityTypeKey = "party.person",
                Key = "shirt_size",
                LabelEn = "Shirt Size",
                ValueType = CustomFieldValueType.Text,
                IsActive = true,
            });
            await seedContext.SaveChangesAsync();
        }

        var firstRun = await RunBackfillAsync();
        firstRun.DefinitionsCreated.Should().Be(1);

        var secondRun = await RunBackfillAsync();
        secondRun.DefinitionsCreated.Should().Be(0);
        secondRun.DefinitionsSkippedAlreadyMigrated.Should().Be(1);

        await using var verifyContext = CreateCustomFieldsContext(null);
        var definitionCount = await verifyContext.FieldDefinitions
            .IgnoreQueryFilters()
            .CountAsync(d => d.Id == fieldId);
        definitionCount.Should().Be(1); // no duplicate row from the second run
    }

    // Final review (finding I4): Task 1 added FieldDefinition.IsActive with
    // HasDefaultValue(true), and FieldDefinitionBundleBuilder.Build copies
    // source.IsActive onto the new FieldDefinition. On EF Core versions
    // before 8, a HasDefaultValue(true) config on a bool column could make
    // EF silently OMIT the column from the INSERT whenever the CLR value
    // equals the CLR default (false) -- letting the DATABASE default (true)
    // win instead, which would have defeated this whole fix for exactly the
    // case that matters: a CustomField that was ALREADY deactivated before
    // being backfilled. This repo is on EF Core 10, where that sentinel
    // behavior should not apply -- but nothing else in the suite proves it
    // against a real INSERT (the only other IsActive==false integration
    // coverage in this range reaches it via an UPDATE, e.g.
    // DefinitionDualWriteIntegrationTests' Update-propagation test, where the
    // sentinel issue does not apply). Seeds the CustomField directly
    // (bypassing CreateCustomFieldCommandHandler, which always hardcodes
    // IsActive=true) so the backfill's INSERT is the first and only place
    // this row's IsActive value is ever persisted.
    [Fact]
    public async Task Backfill_ShouldPersistIsActiveFalse_ForAnAlreadyDeactivatedFieldOnAFreshInsert()
    {
        var fieldId = Guid.NewGuid();
        await using (var seedContext = CreateCustomFieldsContext(null))
        {
            seedContext.CustomFields.Add(new CustomField
            {
                Id = fieldId,
                TenantId = null,
                EntityTypeKey = "party.person",
                Key = "retired_field",
                LabelEn = "Retired Field",
                ValueType = CustomFieldValueType.Text,
                IsActive = false, // already deactivated BEFORE backfill runs
            });
            await seedContext.SaveChangesAsync();
        }

        var result = await RunBackfillAsync();
        result.DefinitionsCreated.Should().Be(1);

        // Fresh DbContext, not the one the backfill ran under -- same
        // cross-request-read technique this file's own idempotency test
        // uses, so this assertion reads back what actually committed to
        // Postgres rather than the first context's own change tracker.
        await using var verifyContext = CreateCustomFieldsContext(null);
        var twin = await verifyContext.FieldDefinitions
            .IgnoreQueryFilters()
            .SingleAsync(d => d.Id == fieldId);
        twin.IsActive.Should().BeFalse();
    }

    private async Task<BackfillFieldDefinitionsResult> RunBackfillAsync()
    {
        await using var context = CreateCustomFieldsContext(null);
        var currentUser = new TestSuperAdminCurrentUser();

        var handler = new BackfillFieldDefinitionsCommandHandler(
            new CustomFieldRepository(context),
            new FieldDefinitionRepository(context),
            currentUser,
            BuildSingleContextScopeFactory(context),
            NullLogger<BackfillFieldDefinitionsCommandHandler>.Instance,
            new PassthroughLocalizer(),
            new FieldDefinitionBundleBuilder(BuildValueTypeHandlerRegistry()));

        var result = await handler.Handle(new BackfillFieldDefinitionsCommand(), CancellationToken.None);
        result.IsSuccess.Should().BeTrue();

        return result.Value;
    }

    /// <summary>
    /// Wave 2 Step 2.1 Task 9: real registry + real handlers -- same convention
    /// ReadCutoverIntegrationTests.cs/DualWriteIntegrationTests.cs already use for
    /// this exact helper. A single PassthroughLocalizer instance is fine to share
    /// across the handlers that need ILocalizer: it's stateless.
    /// </summary>
    private static IValueTypeHandlerRegistry BuildValueTypeHandlerRegistry()
    {
        var localizer = new PassthroughLocalizer();
        return new ValueTypeHandlerRegistry(new IValueTypeHandler[]
        {
            new TextValueTypeHandler(localizer, NullLogger<TextValueTypeHandler>.Instance),
            new NumberValueTypeHandler(localizer),
            new BooleanValueTypeHandler(localizer),
            new DateValueTypeHandler(localizer),
            new SelectValueTypeHandler(localizer),
        });
    }

    /// <summary>
    /// The handler's per-row scopes only need the 3 new repositories + the
    /// unit of work, all backed by the SAME already-open DbContext this test
    /// controls directly -- unlike the production DI graph, there is no
    /// per-row fresh-connection isolation to verify here (that is a
    /// structural property already reviewed in Task 5, not something this
    /// integration test needs to re-prove); this test's job is proving the
    /// DATA lands correctly against a real Postgres.
    /// </summary>
    private static IServiceScopeFactory BuildSingleContextScopeFactory(PostgreSqlCustomFieldsDbContext context)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IFieldDefinitionRepository>(new FieldDefinitionRepository(context));
        services.AddSingleton<IFieldVersionRepository>(new FieldVersionRepository(context));
        services.AddSingleton<IFieldOptionRepository>(new FieldOptionRepository(context));
        services.AddSingleton<ICustomFieldsUnitOfWork>(new CustomFieldsUnitOfWork(context));
        return services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
    }

    private PostgreSqlCustomFieldsDbContext CreateCustomFieldsContext(Guid? tenantId)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlCustomFieldsDbContext>()
            .UseNpgsql(Factory.ConnectionString)
            .Options;

        return new PostgreSqlCustomFieldsDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql", ConnectionString = Factory.ConnectionString },
            new TestSuperAdminCurrentUser(tenantId));
    }

    private sealed class TestSuperAdminCurrentUser(Guid? tenantId = null) : ICurrentUser
    {
        public Guid? Id { get; } = Guid.Parse("99999999-9999-9999-9999-999999999999");
        public string? Username => "backfill-integration-test";
        public bool IsAuthenticated => true;
        public bool IsAdmin => true;
        public bool IsSuperAdmin => true;
        public bool IsSystemProtectedAdmin => false;
        public Guid? TenantId => tenantId;
        public Guid? ClaimTenantId => tenantId;
        public string? TenantHierarchyPath => null;
        public bool IncludeChildTenants => false;
        public Guid? ContextTenantId => null;
        public IEnumerable<string> Roles => Array.Empty<string>();
        public IEnumerable<string> Permissions => Array.Empty<string>();
        public IReadOnlyDictionary<string, List<string>> RestrictedFields { get; } = new Dictionary<string, List<string>>();
        public IReadOnlyDictionary<string, string> PermissionScopes { get; } = new Dictionary<string, string>();
        public string? IpAddress => null;
        public string? UserAgent => null;
        public bool HasPermission(string permission) => true;
        public bool HasPermissionForTenant(string permission, Guid? targetTenantId) => true;
        public bool CanAccessTenant(Guid? targetTenantId) => true;
        public bool HasRole(string role) => false;
        public string? GetClaim(string claimType) => null;
    }

    private sealed class PassthroughLocalizer : ILocalizer
    {
        public string this[string key] => key;
        public string this[string key, object args] => key;
        public string Entity(string entityName) => entityName;
        public string NotFound(string entityName) => $"{entityName} not found";
        public string AlreadyExists(string entityName) => $"{entityName} already exists";
        public string Required(string fieldName) => $"{fieldName} is required";
        public string InvalidFormat(string fieldName) => $"{fieldName} format is invalid";
        public string CreateSuccess(string entityName) => $"{entityName} created successfully";
        public string UpdateSuccess(string entityName) => $"{entityName} updated successfully";
        public string DeleteSuccess(string entityName) => $"{entityName} deleted successfully";
        public string Plural(string key, int count, object? args = null) => key;
        public string CurrentLanguage => "en";
    }
}
