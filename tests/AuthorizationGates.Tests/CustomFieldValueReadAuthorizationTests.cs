using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Queries;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Proves the three refusals guarding a custom-field value read: the caller must hold the owning
/// resource's view permission, holding a DIFFERENT module's view permission is not a substitute,
/// and a record belonging to another tenant is unreachable even for a caller who does hold the
/// right permission.
///
/// <para>
/// None of the three was provable before. Every integration-test caller in the codebase answered
/// <c>true</c> to <c>HasPermission</c> for any string it was handed, which made the first two
/// refusals unreachable, and reported whatever tenant it was constructed with while granting
/// <c>CanAccessTenant</c> unconditionally, which made the third meaningless.
/// </para>
///
/// <para>
/// Handler-level rather than through <c>TestWebApplicationFactory</c>: that factory is
/// Testcontainers-backed and cannot start without Docker. The tenant case still exercises real
/// tenant semantics because <see cref="TenantScopedEntityExistenceRegistry"/> models the one
/// property the production existence checkers get from their tenant-filtered DbContext -- a row
/// is visible under its owning tenant and no other.
/// </para>
/// </summary>
public sealed class CustomFieldValueReadAuthorizationTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    private readonly ICustomFieldRepository _definitions = Substitute.For<ICustomFieldRepository>();
    private readonly ICustomFieldValueRepository _values =
        Substitute.For<ICustomFieldValueRepository>();
    private readonly IEntityFieldValueRepository _entityFieldValues =
        Substitute.For<IEntityFieldValueRepository>();
    private readonly IFieldVisibilityRuleLoader _visibilityRules =
        Substitute.For<IFieldVisibilityRuleLoader>();
    private readonly TwoModuleEntityTypeRegistry _entityTypes = new();
    private readonly TenantScopedEntityExistenceRegistry _existence = new();
    private readonly PassthroughLocalizer _l = new();
    private readonly FakeIdEncryptionService _enc = new();

    public CustomFieldValueReadAuthorizationTests()
    {
        // No definitions and no stored values anywhere. A permitted read therefore succeeds with
        // an empty list, which is the cleanest possible positive control: any non-empty result
        // would be about projection, and these tests are only about who gets through the door.
        _definitions
            .GetActiveByEntityTypeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new List<CustomField>());
        _values
            .GetByOwnerAsync(Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new List<CustomFieldValue>());
    }

    // ── The permission gate ─────────────────────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(GetEntityCustomFieldValuesQueryHandler),
        "the owning entity type's \"{resource}.view\" permission gates every custom-field value read"
    )]
    public async Task Read_ShouldRefuse_WhenCallerHoldsNoPermissionAtAll()
    {
        var caller = FakeCurrentUser.Authenticated().ForTenant(TenantA);

        var result = await BuildHandler(caller)
            .Handle(
                new GetEntityCustomFieldValuesQuery(
                    TwoModuleEntityTypeRegistry.ContactPersonKey,
                    null
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Read_ShouldSucceed_WhenCallerHoldsTheOwningResourceViewPermission()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions($"{TwoModuleEntityTypeRegistry.ContactPersonResource}.view");

        var result = await BuildHandler(caller)
            .Handle(
                new GetEntityCustomFieldValuesQuery(
                    TwoModuleEntityTypeRegistry.ContactPersonKey,
                    null
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Read_ShouldRefuse_WhenCallerHoldsTheOwningResourceUpdateButNotView()
    {
        // Update is not a superset of view here: the read path asks for ".view" by name, and a
        // caller provisioned only to write must not thereby be able to read.
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions($"{TwoModuleEntityTypeRegistry.ContactPersonResource}.update");

        var result = await BuildHandler(caller)
            .Handle(
                new GetEntityCustomFieldValuesQuery(
                    TwoModuleEntityTypeRegistry.ContactPersonKey,
                    null
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    // ── The cross-permission case ───────────────────────────────────────────────

    [Fact]
    public async Task Read_ShouldRefuse_WhenCallerHoldsADifferentModulesViewPermission()
    {
        // The caller is a legitimate, fully-provisioned reader of Communication's message
        // templates. That must buy exactly nothing against Contacts's people. This is the case
        // a fake answering true to every permission string could never fail on -- it would report
        // the caller as holding "person-profiles.view" purely because it was asked.
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(
                $"{TwoModuleEntityTypeRegistry.MessageTemplateResource}.view",
                $"{TwoModuleEntityTypeRegistry.MessageTemplateResource}.update"
            );

        var result = await BuildHandler(caller)
            .Handle(
                new GetEntityCustomFieldValuesQuery(
                    TwoModuleEntityTypeRegistry.ContactPersonKey,
                    null
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task Read_ShouldSucceedOnTheEntityTypeTheCallerActuallyHolds()
    {
        // The mirror of the previous test, on the same caller. Together they show the permission
        // is matched to the entity type's owning resource rather than merely counted.
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions($"{TwoModuleEntityTypeRegistry.MessageTemplateResource}.view");

        var allowed = await BuildHandler(caller)
            .Handle(
                new GetEntityCustomFieldValuesQuery(
                    TwoModuleEntityTypeRegistry.MessageTemplateKey,
                    null
                ),
                CancellationToken.None
            );

        var refused = await BuildHandler(caller)
            .Handle(
                new GetEntityCustomFieldValuesQuery(
                    TwoModuleEntityTypeRegistry.ContactPersonKey,
                    null
                ),
                CancellationToken.None
            );

        allowed.IsSuccess.Should().BeTrue();
        refused.IsSuccess.Should().BeFalse();
        refused.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    // ── The tenant-isolation gate ───────────────────────────────────────────────

    [Fact]
    public async Task Read_ShouldRefuse_WhenTheRecordBelongsToAnotherTenant()
    {
        var ownerId = Guid.NewGuid();
        _existence.WithRow(TwoModuleEntityTypeRegistry.ContactPersonKey, ownerId, TenantA);

        // Tenant B's caller holds the correct permission. The only thing wrong is whose record
        // it is, which is precisely the property under test.
        var intruder = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantB)
            .WithPermissions($"{TwoModuleEntityTypeRegistry.ContactPersonResource}.view");

        var result = await BuildHandler(intruder)
            .Handle(
                new GetEntityCustomFieldValuesQuery(
                    TwoModuleEntityTypeRegistry.ContactPersonKey,
                    _enc.Encrypt(ownerId)
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);

        // And the refusal came from asking under the caller's own tenant, not from asking under
        // no tenant at all. A handler that forwarded null here would also refuse, for the wrong
        // reason, and would start leaking the moment a null-tenant row existed.
        _existence.Queries.Should().ContainSingle().Which.Should().Be((TenantB, ownerId));
    }

    [Fact]
    public async Task Read_ShouldSucceed_WhenTheRecordBelongsToTheCallersOwnTenant()
    {
        var ownerId = Guid.NewGuid();
        _existence.WithRow(TwoModuleEntityTypeRegistry.ContactPersonKey, ownerId, TenantA);

        var owner = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions($"{TwoModuleEntityTypeRegistry.ContactPersonResource}.view");

        var result = await BuildHandler(owner)
            .Handle(
                new GetEntityCustomFieldValuesQuery(
                    TwoModuleEntityTypeRegistry.ContactPersonKey,
                    _enc.Encrypt(ownerId)
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Read_ShouldRefuse_ForACrossTenantRecordBeforeTheDrillDownPermissionIsHeld()
    {
        var ownerId = Guid.NewGuid();
        _existence.WithRow(TwoModuleEntityTypeRegistry.ContactPersonKey, ownerId, TenantA);

        // Asking to operate inside tenant A without holding tenants.drill_down. Production gates
        // the X-Tenant-Context override behind that permission, so the request is inert and the
        // caller stays in tenant B.
        var intruder = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantB)
            .WithTenantContext(TenantA)
            .WithPermissions($"{TwoModuleEntityTypeRegistry.ContactPersonResource}.view");

        intruder.ContextTenantId.Should().BeNull();
        // EffectiveTenantId is a default interface member, so it reads through ICurrentUser.
        ((ICurrentUser)intruder).EffectiveTenantId.Should().Be(TenantB);

        var result = await BuildHandler(intruder)
            .Handle(
                new GetEntityCustomFieldValuesQuery(
                    TwoModuleEntityTypeRegistry.ContactPersonKey,
                    _enc.Encrypt(ownerId)
                ),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    // ── Handler construction ────────────────────────────────────────────────────

    private GetEntityCustomFieldValuesQueryHandler BuildHandler(ICurrentUser caller) =>
        new(
            _definitions,
            _values,
            _entityFieldValues,
            _entityTypes,
            _existence,
            caller,
            _enc,
            _l,
            Substitute.For<IFeatureChecker>(),
            Options.Create(new CustomFieldsCutoverOptions()),
            Array.Empty<IModuleFeatureProvider>(),
            BuildValueTypeHandlerRegistry(),
            // The real resolver, reading the caller's own RestrictedFields. Substituting it would
            // put a mock between the caller and the field-level-security decision.
            new CustomFieldRestrictionResolver(
                caller,
                NullLogger<CustomFieldRestrictionResolver>.Instance
            ),
            _visibilityRules,
            // The real evaluator: a pure function, so a substitute would make the assertions
            // statements about a mock rather than about behaviour.
            new FieldVisibilityEvaluator()
        );

    private IValueTypeHandlerRegistry BuildValueTypeHandlerRegistry()
    {
        return new ValueTypeHandlerRegistry(
            new IValueTypeHandler[]
            {
                new TextValueTypeHandler(_l, NullLogger<TextValueTypeHandler>.Instance),
                new NumberValueTypeHandler(_l),
                new BooleanValueTypeHandler(_l),
                new DateValueTypeHandler(_l),
                new SelectValueTypeHandler(_l),
            }
        );
    }
}
