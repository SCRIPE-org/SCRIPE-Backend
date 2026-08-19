using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.DTOs;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using Microsoft.Extensions.Logging.Abstractions;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using CustomFields.Infrastructure.Persistence.Repositories;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace API.IntegrationTests.CustomFields;

/// <summary>
/// Wave 2 Step 2.4 (ruling D1) reachability proof + fix regression, against a real
/// (Testcontainers) Postgres and the REAL production JSON options.
///
/// The pre-plan analysis flagged this as unconfirmed: does a raw out-of-range numeric
/// "valueType" in a request body (e.g. 999, bypassing named-member validation since
/// System.Text.Json's JsonStringEnumConverter does not range-check enums on read by CLR
/// default) actually reach <see cref="CreateCustomFieldCommandHandler"/> and get
/// persisted, or does deserialization reject it first? This suite answers that for real
/// instead of assuming the inferred System.Text.Json behavior is correct:
///
/// 1. <see cref="Deserialize_ShouldAcceptOutOfRangeNumericValueType_ThroughTheRealProductionJsonOptions"/>
///    resolves the ACTUAL <c>Microsoft.AspNetCore.Mvc.JsonOptions</c> this app registers
///    in ServiceExtensions.cs (a bare <c>new JsonStringEnumConverter()</c>, whose
///    AllowIntegerValues defaults to true) from the live DI container this
///    WebApplicationFactory boots -- not a hand-copied JsonSerializerOptions that could
///    drift from what production actually uses -- and deserializes a JSON body carrying
///    "valueType": 999 into <see cref="CreateCustomFieldRequest"/> exactly the way ASP.NET
///    Core's [FromBody] model binding would. Confirms: no exception, the enum property
///    ends up holding the raw out-of-range value, and <see cref="Enum.IsDefined"/> proves
///    it is not one of the 5 real <see cref="CustomFieldValueType"/> members -- i.e. the
///    bypass vector is real and live-reachable, not merely theoretical.
/// 2. <see cref="Handle_ShouldRejectAndPersistNothing_ForTheSameOutOfRangeValueTypeThatDeserializationAccepted"/>
///    takes that exact deserialized, bypassed value and runs it through the REAL
///    <see cref="CreateCustomFieldCommandHandler"/> (real Postgres-backed repositories,
///    same construction convention as ValueTypeHandlerIntegrationTests.cs' BuildCreateHandler),
///    proving the D1 fix (the handler's own <c>IValueTypeHandlerRegistry.TryGet</c> guard)
///    is what actually stops it -- a clean validation Error, and zero rows persisted --
///    closing the loop end to end: JSON accepts it, the handler now rejects it.
/// </summary>
[Collection("DatabaseCollection")]
public sealed class CreateCustomFieldValueTypeReachabilityIntegrationTests : BaseIntegrationTest
{
    private const string EntityTypeKey = "party.person";
    private const string OutOfRangeValueTypeJson = """
        {
          "entityTypeKey": "party.person",
          "key": "bogus_field",
          "labelEn": "Bogus",
          "valueType": 999,
          "isRequired": false,
          "sortOrder": 0
        }
        """;

    public CreateCustomFieldValueTypeReachabilityIntegrationTests(TestWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public void Deserialize_ShouldAcceptOutOfRangeNumericValueType_ThroughTheRealProductionJsonOptions()
    {
        var jsonOptions = Factory.Services.GetRequiredService<IOptions<JsonOptions>>().Value;

        var request = JsonSerializer.Deserialize<CreateCustomFieldRequest>(
            OutOfRangeValueTypeJson, jsonOptions.JsonSerializerOptions);

        request.Should().NotBeNull();
        request!.ValueType.Should().Be((CustomFieldValueType)999);
        Enum.IsDefined(request.ValueType).Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ShouldRejectAndPersistNothing_ForTheSameOutOfRangeValueTypeThatDeserializationAccepted()
    {
        var jsonOptions = Factory.Services.GetRequiredService<IOptions<JsonOptions>>().Value;
        var request = JsonSerializer.Deserialize<CreateCustomFieldRequest>(
            OutOfRangeValueTypeJson, jsonOptions.JsonSerializerOptions)!;

        var tenantId = Guid.NewGuid();
        var currentUser = new TestCurrentUser(tenantId);

        await using var context = CreateCustomFieldsContext(tenantId);
        var handler = BuildCreateHandler(context, currentUser);

        // Same bridging CustomFieldsController.CreateCustomField does from the DTO to
        // the command -- not hand-picking only the fields this scenario cares about.
        var command = new CreateCustomFieldCommand(
            request.EntityTypeKey, request.Key, request.LabelEn, request.LabelAr,
            request.PlaceholderEn, request.PlaceholderAr, request.ValueType, request.IsRequired,
            request.Options, request.SortOrder, request.IsGlobal);

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);

        var repository = new CustomFieldRepository(context);
        var persisted = await repository.KeyExistsAsync(EntityTypeKey, "bogus_field", null, CancellationToken.None);
        persisted.Should().BeFalse();
    }

    private static CreateCustomFieldCommandHandler BuildCreateHandler(
        PostgreSqlCustomFieldsDbContext context, ICurrentUser currentUser)
    {
        var registry = BuildValueTypeHandlerRegistry();
        return new CreateCustomFieldCommandHandler(
            new CustomFieldRepository(context),
            new FakeIdEncryptionService(),
            new CustomFieldsUnitOfWork(context),
            new FakeEntityTypeRegistry(),
            currentUser,
            new PassthroughLocalizer(),
            new FakeFeatureChecker(),
            new FieldDefinitionRepository(context),
            new FieldVersionRepository(context),
            new FieldOptionRepository(context),
            new FieldDefinitionBundleBuilder(registry),
            registry,
            new FieldGroupRepository(context),
            new FakeFieldRestrictionQuery());
    }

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

    private PostgreSqlCustomFieldsDbContext CreateCustomFieldsContext(Guid? tenantId)
    {
        var options = new DbContextOptionsBuilder<PostgreSqlCustomFieldsDbContext>()
            .UseNpgsql(Factory.ConnectionString)
            .Options;

        return new PostgreSqlCustomFieldsDbContext(
            options,
            new DatabaseOptions { Provider = "PostgreSql", ConnectionString = Factory.ConnectionString },
            new TestCurrentUser(tenantId));
    }

    // ------------------------------------------------------------------
    // Hand-written fakes -- same "construct directly, no mocks" convention as every
    // other file in this directory (each file duplicates its own copies rather than
    // sharing, per ValueTypeHandlerIntegrationTests.cs' own class doc comment).
    // ------------------------------------------------------------------

    private sealed class TestCurrentUser(Guid? tenantId = null) : ICurrentUser
    {
        public Guid? Id { get; } = Guid.Parse("66666666-6666-6666-6666-666666666666");
        public string? Username => "value-type-reachability-integration-test";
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

    private sealed class FakeIdEncryptionService : IIdEncryptionService
    {
        public string Encrypt(Guid id) => id.ToString();
        public Guid Decrypt(string encryptedId) => Guid.Parse(encryptedId);
        public Guid? TryDecrypt(string encryptedId) => Guid.TryParse(encryptedId, out var id) ? id : null;

        public string EncryptInt(int id) => id.ToString();
        public int DecryptInt(string encryptedId) => int.Parse(encryptedId);
        public string EncryptString(string plainText) => plainText;
        public string DecryptString(string encryptedText) => encryptedText;
    }

    private sealed class FakeEntityTypeRegistry : IEntityTypeRegistry
    {
        private static readonly EntityTypeItem PartyPerson =
            new(EntityTypeKey, "PartyKernel", "Party Person", "الشخص", "party-people");

        public void Register(
            string key, string owningModule, string displayNameEn, string displayNameAr,
            string permissionResource, bool hasFrontendScreen = true)
        {
            // No-op: this fake's one entry is fixed at construction.
        }

        public bool IsRegistered(string key) => key == PartyPerson.Key;

        public EntityTypeItem? Get(string key) => key == PartyPerson.Key ? PartyPerson : null;

        public IReadOnlyList<EntityTypeItem> GetAll() => new[] { PartyPerson };
    }

    private sealed class FakeFieldRestrictionQuery : IFieldRestrictionQuery
    {
        // Always empty: none of the tests in this file exercise Tier 1 ruling R6's
        // required-vs-restricted guard (CreateCustomFieldCommandHandler /
        // UpdateCustomFieldCommandHandler), including the cases here that DO
        // construct a command with IsRequired: true -- those must keep succeeding,
        // which "nothing is restricted anywhere" is the correct default for.
        public Task<IReadOnlySet<string>> GetFieldsRestrictedByAnyoneAsync(
            string permissionResource, CancellationToken ct) =>
            Task.FromResult<IReadOnlySet<string>>(new HashSet<string>());
    }

    private sealed class FakeFeatureChecker : IFeatureChecker
    {
        public Task<bool> IsEnabledAsync(Guid tenantId, string featureName, CancellationToken ct = default) =>
            Task.FromResult(true);

        public Task<int> GetLimitAsync(Guid tenantId, string featureName, CancellationToken ct = default) =>
            Task.FromResult(-1);

        public Task<int> GetTenantTierLevelAsync(Guid tenantId, CancellationToken ct = default) =>
            Task.FromResult(0);
    }
}
