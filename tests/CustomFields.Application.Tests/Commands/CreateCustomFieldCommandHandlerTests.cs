using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.DTOs;
using CustomFields.Application.Policies;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace CustomFields.Application.Tests.Commands;

using Entity = CustomFields.Domain.Entities.CustomField;

public sealed class CreateCustomFieldCommandHandlerTests
{
    private readonly ICustomFieldRepository _repository = Substitute.For<ICustomFieldRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork =
        Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IFieldDefinitionRepository _fieldDefinitions =
        Substitute.For<IFieldDefinitionRepository>();
    private readonly IFieldVersionRepository _fieldVersions =
        Substitute.For<IFieldVersionRepository>();
    private readonly IFieldOptionRepository _fieldOptions =
        Substitute.For<IFieldOptionRepository>();
    private readonly IFieldDefinitionBundleBuilder _bundleBuilder =
        Substitute.For<IFieldDefinitionBundleBuilder>();
    private readonly IFieldGroupRepository _fieldGroups = Substitute.For<IFieldGroupRepository>();
    private readonly IFieldRestrictionQuery _fieldRestrictions =
        Substitute.For<IFieldRestrictionQuery>();

    // Wave 2 Step 2.1 Task 9: real registry + real handlers (not mocked) -- same
    // "construct directly" convention GetEntityCustomFieldValuesQueryHandlerTests/
    // SaveEntityCustomFieldValuesCommandHandlerTests already use. Both this
    // handler's own Options-ownership check and the real FieldDefinitionBundleBuilder
    // below depend on it.
    private readonly IValueTypeHandlerRegistry _registry;

    private readonly CreateCustomFieldCommandHandler _handler;

    public CreateCustomFieldCommandHandlerTests()
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.IsAdmin.Returns(true);
        _currentUser.TenantId.Returns(Guid.NewGuid());

        _featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        _registry = new ValueTypeHandlerRegistry(
            new IValueTypeHandler[]
            {
                new TextValueTypeHandler(_l, NullLogger<TextValueTypeHandler>.Instance),
                new NumberValueTypeHandler(_l),
                new BooleanValueTypeHandler(_l),
                new DateValueTypeHandler(_l),
                new SelectValueTypeHandler(_l),
            }
        );

        // Delegates to a REAL FieldDefinitionBundleBuilder rather than hand-rolling a
        // fake bundle -- keeps this fixture's twin data self-consistent with the actual
        // builder's mapping (Task 1) without duplicating its logic here.
        var realBundleBuilder = new FieldDefinitionBundleBuilder(_registry);
        _bundleBuilder
            .Build(Arg.Any<Entity>())
            .Returns(ci => realBundleBuilder.Build(ci.Arg<Entity>()));

        _handler = new CreateCustomFieldCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _entityTypes,
            _l,
            _featureChecker,
            _fieldDefinitions,
            _fieldVersions,
            _fieldOptions,
            _bundleBuilder,
            _registry,
            _fieldGroups,
            _fieldRestrictions,
            new CustomFieldScopePolicy(_currentUser, _l)
        );
    }

    private static CreateCustomFieldCommand ValidCommand(
        CustomFieldValueType type = CustomFieldValueType.Text,
        string? options = null,
        bool isGlobal = false,
        string? optionsAr = null
    ) =>
        new(
            "contacts.person",
            "shirt_size",
            "Shirt Size",
            "مقاس القميص",
            null,
            null,
            type,
            false,
            options,
            0,
            isGlobal,
            OptionsAr: optionsAr
        );

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenCreatedSuccessfully()
    {
        var command = ValidCommand();
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _repository
            .KeyExistsAsync("contacts.person", "shirt_size", null, Arg.Any<CancellationToken>())
            .Returns(false);
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-id");
        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStampCurrentTenant()
    {
        var tenantId = Guid.NewGuid();
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _repository
            .KeyExistsAsync("contacts.person", "shirt_size", null, Arg.Any<CancellationToken>())
            .Returns(false);
        _currentUser.TenantId.Returns(tenantId);

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        await _handler.Handle(ValidCommand(), CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
        captured.IsGloballyAvailable.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenEntityTypeNotRegistered()
    {
        _entityTypes.IsRegistered("contacts.person").Returns(false);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenEntityTypeNotRegistered_BeforeCheckingQuota()
    {
        // Order regression test: the entity-type-registered check must run before the
        // quota check so an unknown key always fails with "unknown entity type", never
        // with a misleading quota error, regardless of tenant context.
        _entityTypes.IsRegistered("contacts.person").Returns(false);
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _featureChecker
            .DidNotReceive()
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(CustomFieldScope.PlatformOnly, false)]
    [InlineData(CustomFieldScope.Global, true)]
    public async Task Handle_ShouldSkipQuotaCheck_AndAssignPlatformOwnedSourceColumns_InTrustedContext(
        CustomFieldScope requestedScope,
        bool isGlobal
    )
    {
        // A trusted platform SuperAdmin explicitly creates a platform-only definition.
        // It used to coalesce TenantId to Guid.Empty and resolve
        // "CustomFields.Fields.MaxPerTenant" for that fake tenant, which fell through to
        // the feature's hardcoded default value of "0". A platform-owned definition
        // is not consuming any one tenant's quota, so it skips the quota check.
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _repository
            .KeyExistsAsync("contacts.person", "shirt_size", null, Arg.Any<CancellationToken>())
            .Returns(false);
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSuperAdmin.Returns(true);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(
            ValidCommand(isGlobal: isGlobal) with
            {
                Scope = requestedScope,
            },
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.TenantId.Should().BeNull();
        captured.IsGloballyAvailable.Should().Be(isGlobal);
        await _featureChecker
            .DidNotReceive()
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenTenantQuotaIsExceeded()
    {
        // No existing test exercises the actual "quota exceeded" branch for a real tenant --
        // prior coverage only proves the check is skipped for no-tenant (global) callers.
        var tenantId = Guid.NewGuid();
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _currentUser.TenantId.Returns(tenantId);
        _featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(5);
        _repository
            .CountAsync(
                Arg.Any<System.Linq.Expressions.Expression<Func<Entity, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(5);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenKeyAlreadyExists()
    {
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _repository
            .KeyExistsAsync("contacts.person", "shirt_size", null, Arg.Any<CancellationToken>())
            .Returns(true);
        _l.AlreadyExists(Arg.Any<string>()).Returns("Already exists");

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenConcurrentCreateRacesPastThePreCheck()
    {
        // The KeyExistsAsync pre-check is TOCTOU-vulnerable under real concurrency: two
        // requests for the same (tenant, entityType, key) can both see "doesn't exist yet",
        // then race on SaveChangesAsync. The loser's DB-level unique-constraint violation
        // (CustomFieldConfiguration.cs: HasIndex(TenantId, EntityTypeKey, Key).IsUnique())
        // surfaces as a DbUpdateException, which CreateCustomFieldCommand handlers must catch
        // and translate -- DomainExceptionHandler<TRequest,TResponse,TException> (fixed to
        // apply to commands as well as queries, see Core.Application/Behaviors/
        // DomainExceptionHandler.cs) only recognizes InvalidOperationException,
        // UnauthorizedAccessException, KeyNotFoundException, and ArgumentException.
        // DbUpdateException is not in that list, so an uncaught one here still falls straight
        // through to GlobalExceptionMiddleware's uncontrolled-500 default arm.
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _repository
            .KeyExistsAsync("contacts.person", "shirt_size", null, Arg.Any<CancellationToken>())
            .Returns(false);
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _l.AlreadyExists(Arg.Any<string>()).Returns("Already exists");

        var uniqueViolation = new DbUpdateException(
            "An error occurred while saving the entity changes.",
            new Exception(
                "SQLite Error 19: 'UNIQUE constraint failed: CustomFields.TenantId, CustomFields.EntityTypeKey, CustomFields.Key'."
            )
        );
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(uniqueViolation);
        _unitOfWork.IsUniqueConstraintViolation(uniqueViolation).Returns(true);

        var result = await _handler.Handle(ValidCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
    }

    [Fact]
    public async Task Handle_ShouldNotSwallowUnrelatedDbUpdateExceptions()
    {
        // Only a genuine uniqueness violation should be translated to Conflict -- any other
        // DbUpdateException (e.g. a real connectivity/constraint failure unrelated to the
        // (tenant, entityType, key) uniqueness rule) must still propagate, not be silently
        // mapped to the wrong error.
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _repository
            .KeyExistsAsync("contacts.person", "shirt_size", null, Arg.Any<CancellationToken>())
            .Returns(false);
        _currentUser.TenantId.Returns(Guid.NewGuid());

        var unrelatedFailure = new DbUpdateException(
            "An error occurred while saving the entity changes.",
            new Exception(
                "A network-related or instance-specific error occurred while establishing a connection to SQL Server."
            )
        );
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(unrelatedFailure);
        _unitOfWork.IsUniqueConstraintViolation(unrelatedFailure).Returns(false);

        var act = async () => await _handler.Handle(ValidCommand(), CancellationToken.None);

        await act.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenNonSuperAdminRequestsGlobal()
    {
        // IsGlobal is client-supplied; the frontend only ever renders the control for
        // a Super Admin, but that's not a security boundary on its own -- a tenant
        // principal sending it directly (stale UI or a deliberate cross-tenant-leak
        // attempt) must be rejected, not silently downgraded to tenant-scoped.
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _currentUser.IsSuperAdmin.Returns(false);

        var result = await _handler.Handle(ValidCommand(isGlobal: true), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(CustomFieldScopeErrorCodes.Forbidden);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectGlobalDefinition_WhenSuperAdminHasAmbientTenant()
    {
        // Tenant context is the hard security boundary. Even a platform Super
        // Admin authoring inside a tenant can create only a tenant definition;
        // publishing globally requires returning to platform context first.
        var tenantId = Guid.NewGuid();
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.IsSuperAdmin.Returns(true);

        var result = await _handler.Handle(ValidCommand(isGlobal: true), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(CustomFieldScopeErrorCodes.Forbidden);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStayTenantScoped_WhenSuperAdminHasAmbientTenantAndDoesNotRequestGlobal()
    {
        // Regression guard: IsGlobal defaulting false must not change today's behavior
        // for a Super Admin who is drilled into a tenant and leaves the override off --
        // still stamped with the ambient tenant, exactly like a tenant admin's own create.
        var tenantId = Guid.NewGuid();
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _repository
            .KeyExistsAsync("contacts.person", "shirt_size", null, Arg.Any<CancellationToken>())
            .Returns(false);
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.IsSuperAdmin.Returns(true);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(ValidCommand(isGlobal: false), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenValueTypeIsNotRegistered()
    {
        // Wave 2 Step 2.4 (ruling D1): a client-supplied ValueType outside the 5
        // registered CustomFieldValueType members (e.g. an out-of-range numeric
        // "valueType": 999 in a raw request body -- System.Text.Json's globally
        // registered JsonStringEnumConverter accepts this without validation, since
        // AllowIntegerValues defaults to true and it never checks CLR enum-member
        // membership for a numeric token; confirmed end-to-end in
        // CreateCustomFieldValueTypeReachabilityIntegrationTests.cs) must be rejected
        // cleanly here. Options-ownership validation alone can't catch it: OwnsOptions
        // degrades gracefully to "not an options-owning type" for an unmapped type
        // (same non-throwing TryGet-backed contract every real consumer in this module
        // already follows), so a caller sending no Options for a bogus ValueType would
        // otherwise sail straight through to persistence.
        _entityTypes.IsRegistered("contacts.person").Returns(true);

        var result = await _handler.Handle(
            ValidCommand((CustomFieldValueType)999),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _featureChecker
            .DidNotReceive()
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenSelectFieldHasNoOptions()
    {
        _entityTypes.IsRegistered("contacts.person").Returns(true);

        var result = await _handler.Handle(
            ValidCommand(CustomFieldValueType.Select, options: null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Required);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenNonSelectFieldHasOptions()
    {
        _entityTypes.IsRegistered("contacts.person").Returns(true);

        var result = await _handler.Handle(
            ValidCommand(CustomFieldValueType.Text, options: "a\nb"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldCreateFieldDefinitionVersionAndOptions_Inline()
    {
        var command = ValidCommand(CustomFieldValueType.Select, options: "Small\nMedium");
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _repository
            .KeyExistsAsync("contacts.person", "shirt_size", null, Arg.Any<CancellationToken>())
            .Returns(false);
        _currentUser.TenantId.Returns(Guid.NewGuid());

        await _handler.Handle(command, CancellationToken.None);

        await _fieldDefinitions
            .Received(1)
            .AddAsync(Arg.Any<FieldDefinition>(), Arg.Any<CancellationToken>());
        await _fieldVersions
            .Received(1)
            .AddAsync(Arg.Any<FieldVersion>(), Arg.Any<CancellationToken>());
        await _fieldOptions
            .Received(2)
            .AddAsync(Arg.Any<FieldOption>(), Arg.Any<CancellationToken>());
    }

    // Wave 5 row 5.2: FieldGroupId lives ONLY on the FieldDefinition twin (CustomField
    // has no such column) -- these tests prove the group is resolved, validated, and
    // written onto bundle.Definition, overriding FieldDefinitionBundleBuilder's own
    // hardcoded `FieldGroupId = null`.
    [Fact]
    public async Task Handle_ShouldSetTwinFieldGroupId_WhenFieldGroupIdIsValid()
    {
        var tenantId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var group = new FieldGroup
        {
            Id = groupId,
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
        };
        var command = ValidCommand() with { FieldGroupId = "encrypted-group-id" };

        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _repository
            .KeyExistsAsync("contacts.person", "shirt_size", null, Arg.Any<CancellationToken>())
            .Returns(false);
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("encrypted-group-id").Returns(groupId);
        _fieldGroups.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(group);

        FieldDefinition? captured = null;
        await _fieldDefinitions.AddAsync(
            Arg.Do<FieldDefinition>(d => captured = d),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.FieldGroupId.Should().Be(groupId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenFieldGroupBelongsToAnotherTenant()
    {
        var tenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var group = new FieldGroup
        {
            Id = groupId,
            TenantId = otherTenantId,
            EntityTypeKey = "contacts.person",
        };
        var command = ValidCommand() with { FieldGroupId = "encrypted-group-id" };

        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("encrypted-group-id").Returns(groupId);
        _fieldGroups.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(group);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenFieldGroupEntityTypeDoesNotMatch()
    {
        var tenantId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var group = new FieldGroup
        {
            Id = groupId,
            TenantId = tenantId,
            EntityTypeKey = "contacts.organization",
        };
        var command = ValidCommand() with { FieldGroupId = "encrypted-group-id" };

        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("encrypted-group-id").Returns(groupId);
        _fieldGroups.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(group);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldAllowGlobalFieldGroup_RegardlessOfFieldTenant()
    {
        // A platform-owned (TenantId == null) group is inherited by every tenant --
        // a tenant-scoped field must be assignable into it.
        var tenantId = Guid.NewGuid();
        var groupId = Guid.NewGuid();
        var globalGroup = new FieldGroup
        {
            Id = groupId,
            TenantId = null,
            EntityTypeKey = "contacts.person",
        };
        var command = ValidCommand() with { FieldGroupId = "encrypted-group-id" };

        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _repository
            .KeyExistsAsync("contacts.person", "shirt_size", null, Arg.Any<CancellationToken>())
            .Returns(false);
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("encrypted-group-id").Returns(groupId);
        _fieldGroups.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(globalGroup);

        FieldDefinition? captured = null;
        await _fieldDefinitions.AddAsync(
            Arg.Do<FieldDefinition>(d => captured = d),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured!.FieldGroupId.Should().Be(groupId);
    }

    // -- Tier 1 field-level security, ruling R6, the CREATE half (slice 4) ------
    //
    // A required field with no stored value can never satisfy a caller restricted from
    // supplying it -- SaveEntityCustomFieldValuesCommandHandler's required check has no
    // branch that treats "restricted" as "satisfied". These cases pin the config-time
    // guard that exists to prevent that combination from ever being created.

    [Fact]
    public async Task Handle_ShouldReject_WhenTheNewFieldWouldBeRequiredAndIsAlreadyRestrictedElsewhere()
    {
        var command = ValidCommand() with { IsRequired = true };
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _entityTypes
            .Get("contacts.person")
            .Returns(
                new EntityTypeItem("contacts.person", "Contacts", "Person", "شخص", "person-profiles")
            );
        _repository
            .KeyExistsAsync("contacts.person", "shirt_size", null, Arg.Any<CancellationToken>())
            .Returns(false);
        _fieldRestrictions
            .GetFieldsRestrictedByAnyoneAsync("person-profiles", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "shirt_size" });

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldSucceed_WhenRequiredAndNothingRestrictsThisKey()
    {
        var command = ValidCommand() with { IsRequired = true };
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _entityTypes
            .Get("contacts.person")
            .Returns(
                new EntityTypeItem("contacts.person", "Contacts", "Person", "شخص", "person-profiles")
            );
        _repository
            .KeyExistsAsync("contacts.person", "shirt_size", null, Arg.Any<CancellationToken>())
            .Returns(false);
        _fieldRestrictions
            .GetFieldsRestrictedByAnyoneAsync("person-profiles", Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "some_other_field" });

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldNotCheckRestrictions_WhenTheFieldIsNotRequired()
    {
        var command = ValidCommand() with { IsRequired = false };
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _entityTypes
            .Get("contacts.person")
            .Returns(
                new EntityTypeItem("contacts.person", "Contacts", "Person", "شخص", "person-profiles")
            );
        _repository
            .KeyExistsAsync("contacts.person", "shirt_size", null, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        // An optional field can be restricted freely -- there is nothing to guard, and
        // the cross-module round trip should not even fire.
        await _fieldRestrictions
            .DidNotReceiveWithAnyArgs()
            .GetFieldsRestrictedByAnyoneAsync(default!, default);
    }

    [Fact]
    public async Task Handle_ShouldSkipTheCheck_WhenTheEntityTypeResourceCannotBeResolved()
    {
        // This guard must never itself become a reason a legitimate create cannot
        // proceed -- an unresolvable resource fails open on the CHECK, not on the
        // create.
        var command = ValidCommand() with { IsRequired = true };
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _entityTypes.Get("contacts.person").Returns((EntityTypeItem?)null);
        _repository
            .KeyExistsAsync("contacts.person", "shirt_size", null, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _fieldRestrictions
            .DidNotReceiveWithAnyArgs()
            .GetFieldsRestrictedByAnyoneAsync(default!, default);
    }

    [Fact]
    public async Task Handle_ShouldPersistArabicOptions_ForATypeThatOwnsOptions()
    {
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _repository
            .KeyExistsAsync("contacts.person", "shirt_size", null, Arg.Any<CancellationToken>())
            .Returns(false);
        _currentUser.TenantId.Returns(Guid.NewGuid());
        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        await _handler.Handle(
            ValidCommand(
                CustomFieldValueType.Select,
                options: "Small\nLarge",
                optionsAr: "صغير\nكبير"
            ),
            CancellationToken.None
        );

        captured!.OptionsAr.Should().Be("صغير\nكبير");
    }

    [Fact]
    public async Task Handle_ShouldNullArabicOptions_ForATypeThatOwnsNoOptions()
    {
        // Gated on the SAME ownership check as Options. Without it, a Text field would carry orphan
        // Arabic labels that resurface the moment someone flips its type to Select -- options nobody
        // configured, in a language the English list has no counterpart for.
        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _repository
            .KeyExistsAsync("contacts.person", "shirt_size", null, Arg.Any<CancellationToken>())
            .Returns(false);
        _currentUser.TenantId.Returns(Guid.NewGuid());
        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        await _handler.Handle(
            ValidCommand(CustomFieldValueType.Text, optionsAr: "صغير\nكبير"),
            CancellationToken.None
        );

        captured!.OptionsAr.Should().BeNull();
    }

    // -- Wave 6 ruling R10: the classification write path ---------------------------------------

    /// <summary>
    /// The arrangement every other test in this file performs inline, plus the capture of the entity
    /// actually handed to the repository.
    /// </summary>
    private async Task<Entity> CreateAndCaptureAsync(CreateCustomFieldCommand command)
    {
        _entityTypes.IsRegistered(command.EntityTypeKey).Returns(true);
        _repository
            .KeyExistsAsync(command.EntityTypeKey, command.Key, null, Arg.Any<CancellationToken>())
            .Returns(false);
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        var result = await _handler.Handle(command, CancellationToken.None);
        result.IsFailure.Should().BeFalse();

        return (Entity)
            _repository
                .ReceivedCalls()
                .Where(c => c.GetMethodInfo().Name == nameof(ICustomFieldRepository.AddAsync))
                .Select(c => c.GetArguments()[0]!)
                .Single();
    }

    [Fact]
    public async Task Handle_ShouldPersistTheRequestedClassification()
    {
        var captured = await CreateAndCaptureAsync(
            new CreateCustomFieldCommand(
                "contacts.person",
                "medical_note",
                "Medical note",
                null,
                null,
                null,
                CustomFieldValueType.Text,
                false,
                null,
                0,
                Sensitivity: FieldSensitivity.Restricted,
                IsExportable: false
            )
        );

        captured.Sensitivity.Should().Be(FieldSensitivity.Restricted);
        captured.IsExportable.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_ShouldDefaultToExportableAndUnclassified_WhenTheClientSendsNeither()
    {
        // The default is load-bearing: the FieldDefinition twin column was hardcoded false, which is
        // why an exporter honouring it would have emitted zero columns.
        var captured = await CreateAndCaptureAsync(
            new CreateCustomFieldCommand(
                "contacts.person",
                "shirt_size",
                "Shirt size",
                null,
                null,
                null,
                CustomFieldValueType.Text,
                false,
                null,
                0
            )
        );

        captured.IsExportable.Should().BeTrue();
        captured.Sensitivity.Should().Be(FieldSensitivity.None);
    }

    [Fact]
    public async Task Handle_ShouldMaterializeOptionSetAndBindVersion_WhenOptionSetVersionIdProvided()
    {
        var sets = Substitute.For<IOptionSetRepository>();
        var setVersions = Substitute.For<IOptionSetVersionRepository>();
        var items = Substitute.For<IOptionSetItemRepository>();

        var handler = new CreateCustomFieldCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _entityTypes,
            _l,
            _featureChecker,
            _fieldDefinitions,
            _fieldVersions,
            _fieldOptions,
            _bundleBuilder,
            _registry,
            _fieldGroups,
            _fieldRestrictions,
            new CustomFieldScopePolicy(_currentUser, _l),
            sets,
            setVersions,
            items
        );

        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _repository
            .KeyExistsAsync("contacts.person", "priority", null, Arg.Any<CancellationToken>())
            .Returns(false);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-field-id");

        var optionSetId = Guid.NewGuid();
        var optionSetVersionId = Guid.NewGuid();
        var encVersionId = "enc-osv-id";
        _idEncryption.TryDecrypt(encVersionId).Returns(optionSetVersionId);

        var version = new OptionSetVersion
        {
            Id = optionSetVersionId,
            OptionSetId = optionSetId,
            VersionNumber = 1,
            Status = FieldVersionStatus.Published,
            TenantId = _currentUser.TenantId,
        };
        setVersions.GetByIdAsync(optionSetVersionId, Arg.Any<CancellationToken>()).Returns(version);

        var optionSet = new OptionSet
        {
            Id = optionSetId,
            TenantId = _currentUser.TenantId,
            StableKey = "priority_levels",
            LabelEn = "Priority Levels",
        };
        sets.GetByIdAsync(optionSetId, Arg.Any<CancellationToken>()).Returns(optionSet);

        var item1 = new OptionSetItem
        {
            Id = Guid.NewGuid(),
            OptionSetVersionId = optionSetVersionId,
            Key = "high",
            LabelEn = "High",
            LabelAr = "عالي",
            SortOrder = 0,
            Status = FieldOptionStatus.Active,
        };
        var item2 = new OptionSetItem
        {
            Id = Guid.NewGuid(),
            OptionSetVersionId = optionSetVersionId,
            Key = "low",
            LabelEn = "Low",
            LabelAr = "منخفض",
            SortOrder = 1,
            Status = FieldOptionStatus.Active,
        };
        items
            .GetByVersionIdAsync(optionSetVersionId, Arg.Any<CancellationToken>())
            .Returns(new List<OptionSetItem> { item1, item2 });

        var command = new CreateCustomFieldCommand(
            "contacts.person",
            "priority",
            "Priority",
            null,
            null,
            null,
            CustomFieldValueType.Select,
            false,
            null,
            0,
            OptionSetVersionId: encVersionId
        );

        FieldVersion? capturedVersion = null;
        await _fieldVersions.AddAsync(
            Arg.Do<FieldVersion>(v => capturedVersion = v),
            Arg.Any<CancellationToken>()
        );

        var capturedOptions = new List<FieldOption>();
        await _fieldOptions.AddAsync(
            Arg.Do<FieldOption>(o => capturedOptions.Add(o)),
            Arg.Any<CancellationToken>()
        );

        Entity? capturedEntity = null;
        await _repository.AddAsync(
            Arg.Do<Entity>(e => capturedEntity = e),
            Arg.Any<CancellationToken>()
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-field-id");

        capturedEntity.Should().NotBeNull();
        capturedEntity!.Options.Should().Be("High\nLow");
        capturedEntity.OptionsAr.Should().Be("عالي\nمنخفض");

        capturedVersion.Should().NotBeNull();
        capturedVersion!.OptionSetVersionId.Should().Be(optionSetVersionId);

        capturedOptions.Should().HaveCount(2);
        capturedOptions[0].OptionSetItemId.Should().Be(item1.Id);
        capturedOptions[0].Key.Should().Be("high");
        capturedOptions[1].OptionSetItemId.Should().Be(item2.Id);
        capturedOptions[1].Key.Should().Be("low");
    }

    [Fact]
    public async Task Handle_ShouldReturnValidation_WhenOptionSetVersionIdProvidedForNonSelectField()
    {
        var command = new CreateCustomFieldCommand(
            "contacts.person",
            "some_text",
            "Some Text",
            null,
            null,
            null,
            CustomFieldValueType.Text,
            false,
            null,
            0,
            OptionSetVersionId: "enc-osv-id"
        );

        _entityTypes.IsRegistered("contacts.person").Returns(true);
        _l["customFields.optionSetNotAllowedForType"]
            .Returns("Option sets can only be used with options-owning fields.");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
    }
}
