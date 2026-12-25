using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace CustomFields.Application.Tests.Commands;

public sealed class BackfillFieldDefinitionsCommandHandlerTests
{
    private readonly ICustomFieldRepository _customFields =
        Substitute.For<ICustomFieldRepository>();
    private readonly IFieldDefinitionRepository _fieldDefinitions =
        Substitute.For<IFieldDefinitionRepository>();
    private readonly IFieldVersionRepository _fieldVersions =
        Substitute.For<IFieldVersionRepository>();
    private readonly IFieldOptionRepository _fieldOptions =
        Substitute.For<IFieldOptionRepository>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork =
        Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();

    // Wave 2 Step 2.1 Task 9: FieldDefinitionBundleBuilder now depends on
    // IValueTypeHandlerRegistry for its own registry-driven Options-ownership
    // check -- a real registry + real handlers, not mocked.
    private readonly IValueTypeHandlerRegistry _registry;

    private readonly IFieldDefinitionBundleBuilder _bundleBuilder;
    private readonly BackfillFieldDefinitionsCommandHandler _handler;

    public BackfillFieldDefinitionsCommandHandlerTests()
    {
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
        _bundleBuilder = new FieldDefinitionBundleBuilder(_registry);

        // A real, minimal ServiceCollection backs the handler's per-row
        // IServiceScopeFactory.CreateScope() calls -- every inner scope
        // resolves the SAME substituted repository/unit-of-work instances
        // declared above, via .NET's real (not hand-mocked) DI scoping. This
        // is simpler and more faithful than mocking IServiceScope/
        // IServiceProvider directly, and lets every test assert against the
        // same _fieldDefinitions/_fieldVersions/_fieldOptions/_unitOfWork
        // substitutes regardless of which inner scope wrote to them.
        var services = new ServiceCollection();
        services.AddSingleton(_fieldDefinitions);
        services.AddSingleton(_fieldVersions);
        services.AddSingleton(_fieldOptions);
        services.AddSingleton(_unitOfWork);
        var provider = services.BuildServiceProvider();

        _handler = new BackfillFieldDefinitionsCommandHandler(
            _customFields,
            _fieldDefinitions,
            _currentUser,
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<BackfillFieldDefinitionsCommandHandler>.Instance,
            _l,
            _bundleBuilder
        );

        _currentUser.IsSuperAdmin.Returns(true);
        _fieldDefinitions
            .GetAllIdsIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Guid>());

        // Configure repository mocks to return the entity for AddAsync
        _fieldDefinitions
            .AddAsync(Arg.Any<FieldDefinition>(), Arg.Any<CancellationToken>())
            .Returns(x => Task.FromResult(x.Arg<FieldDefinition>()));
        _fieldVersions
            .AddAsync(Arg.Any<FieldVersion>(), Arg.Any<CancellationToken>())
            .Returns(x => Task.FromResult(x.Arg<FieldVersion>()));
        _fieldOptions
            .AddAsync(Arg.Any<FieldOption>(), Arg.Any<CancellationToken>())
            .Returns(x => Task.FromResult(x.Arg<FieldOption>()));
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(0));
    }

    private static CustomField Field(
        Guid id,
        CustomFieldValueType type,
        string? options = null,
        bool isActive = true,
        Guid? tenantId = null
    ) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
            Key = "shirt_size",
            LabelEn = "Shirt Size",
            LabelAr = "مقاس القميص",
            ValueType = type,
            IsRequired = false,
            Options = options,
            SortOrder = 0,
            IsActive = isActive,
            CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenNotSuperAdmin()
    {
        _currentUser.IsSuperAdmin.Returns(false);

        var result = await _handler.Handle(
            new BackfillFieldDefinitionsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _customFields
            .DidNotReceive()
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenTenantScopedSuperAdmin()
    {
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.ClaimTenantId.Returns(Guid.NewGuid());

        var result = await _handler.Handle(
            new BackfillFieldDefinitionsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _customFields
            .DidNotReceive()
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldSkipAlreadyMigratedDefinitions()
    {
        var alreadyMigratedId = Guid.NewGuid();
        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<CustomField> { Field(alreadyMigratedId, CustomFieldValueType.Text) });
        _fieldDefinitions
            .GetAllIdsIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { alreadyMigratedId });

        var result = await _handler.Handle(
            new BackfillFieldDefinitionsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.DefinitionsSkippedAlreadyMigrated.Should().Be(1);
        result.Value.DefinitionsCreated.Should().Be(0);
        await _fieldDefinitions
            .DidNotReceive()
            .AddAsync(Arg.Any<FieldDefinition>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldCreateDefinitionAndVersion_ForNonSelectField_WithNoOptions()
    {
        var sourceId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(
                new List<CustomField>
                {
                    Field(sourceId, CustomFieldValueType.Number, tenantId: tenantId),
                }
            );

        FieldDefinition? capturedDefinition = null;
        _fieldDefinitions
            .AddAsync(
                Arg.Do<FieldDefinition>(d => capturedDefinition = d),
                Arg.Any<CancellationToken>()
            )
            .Returns(x => Task.FromResult(x.Arg<FieldDefinition>()));
        FieldVersion? capturedVersion = null;
        _fieldVersions
            .AddAsync(Arg.Do<FieldVersion>(v => capturedVersion = v), Arg.Any<CancellationToken>())
            .Returns(x => Task.FromResult(x.Arg<FieldVersion>()));

        var result = await _handler.Handle(
            new BackfillFieldDefinitionsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.DefinitionsCreated.Should().Be(1);
        result.Value.OptionsCreated.Should().Be(0);

        capturedDefinition.Should().NotBeNull();
        capturedDefinition!.Id.Should().Be(sourceId); // D2: reused source Guid
        capturedDefinition.TenantId.Should().Be(tenantId);
        capturedDefinition.StableKey.Should().Be("shirt_size");
        capturedDefinition.Status.Should().Be(FieldDefinitionStatus.Published);
        capturedDefinition.CurrentVersionNumber.Should().Be(1);

        capturedVersion.Should().NotBeNull();
        capturedVersion!.FieldDefinitionId.Should().Be(sourceId);
        capturedVersion.VersionNumber.Should().Be(1);
        capturedVersion.ValueType.Should().Be(CustomFieldValueType.Number);
        capturedVersion.Status.Should().Be(FieldVersionStatus.Published); // D7
        capturedVersion
            .PublishedAtUtc.Should()
            .Be(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)); // D7
        capturedVersion.PublishedBy.Should().BeNull(); // D7

        await _fieldOptions
            .DidNotReceive()
            .AddAsync(Arg.Any<FieldOption>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldCreatePositionalOptions_ForSelectField_PreservingDuplicatesAndOrder()
    {
        var sourceId = Guid.NewGuid();
        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(
                new List<CustomField>
                {
                    Field(
                        sourceId,
                        CustomFieldValueType.Select,
                        options: "Small\nMedium\nMedium\nLarge"
                    ),
                }
            );

        var capturedOptions = new List<FieldOption>();
        _fieldOptions
            .AddAsync(
                Arg.Do<FieldOption>(o => capturedOptions.Add(o)),
                Arg.Any<CancellationToken>()
            )
            .Returns(x => Task.FromResult(x.Arg<FieldOption>()));

        var result = await _handler.Handle(
            new BackfillFieldDefinitionsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.OptionsCreated.Should().Be(4); // D8: duplicate "Medium" NOT deduplicated

        capturedOptions.Should().HaveCount(4);
        capturedOptions.Select(o => o.Key).Should().Equal("opt-1", "opt-2", "opt-3", "opt-4"); // D8: positional
        capturedOptions.Select(o => o.LabelEn).Should().Equal("Small", "Medium", "Medium", "Large");
        capturedOptions.Select(o => o.SortOrder).Should().Equal(0, 1, 2, 3);
        capturedOptions.Should().OnlyContain(o => o.Status == FieldOptionStatus.Active);
    }

    [Fact]
    public async Task Handle_ShouldRecordFailure_AndContinueWithRemainingRows_WhenOneDefinitionThrows()
    {
        var failingId = Guid.NewGuid();
        var succeedingId = Guid.NewGuid();
        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(
                new List<CustomField>
                {
                    Field(failingId, CustomFieldValueType.Text),
                    Field(succeedingId, CustomFieldValueType.Text),
                }
            );

        var callCount = 0;
        _fieldDefinitions
            .AddAsync(Arg.Any<FieldDefinition>(), Arg.Any<CancellationToken>())
            .ReturnsForAnyArgs(callInfo =>
            {
                callCount++;
                if (callCount == 1)
                {
                    throw new InvalidOperationException(
                        "wrapper",
                        new InvalidOperationException("simulated failure")
                    );
                }
                return Task.FromResult(callInfo.Arg<FieldDefinition>());
            });

        var result = await _handler.Handle(
            new BackfillFieldDefinitionsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue(); // per-row failures never fail the whole command
        result.Value.DefinitionsCreated.Should().Be(1);
        result.Value.DefinitionsFailed.Should().Be(1);
        result.Value.Failures.Should().ContainSingle(f => f.SourceCustomFieldId == failingId);
        result.Value.Failures.Single().ErrorMessage.Should().Contain("simulated failure");
    }

    [Fact]
    public async Task Handle_ShouldIncludeDeactivatedButNotDeletedDefinitions()
    {
        // D6: IsActive=false is deliberately included (only IsDeleted rows
        // are excluded, upstream in GetAllLiveIgnoringTenantAsync itself --
        // this test documents that the handler applies no additional
        // IsActive filter of its own).
        var sourceId = Guid.NewGuid();
        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(
                new List<CustomField>
                {
                    Field(sourceId, CustomFieldValueType.Text, isActive: false),
                }
            );

        var result = await _handler.Handle(
            new BackfillFieldDefinitionsCommand(),
            CancellationToken.None
        );

        result.Value.DefinitionsCreated.Should().Be(1);
        await _fieldDefinitions
            .Received(1)
            .AddAsync(Arg.Is<FieldDefinition>(d => d.Id == sourceId), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldOpenPlatformCrossTenantRlsElevation_DuringSweepAndSave()
    {
        var rlsElevation = new RlsElevationScope();
        var services = new ServiceCollection();
        services.AddSingleton(_fieldDefinitions);
        services.AddSingleton(_fieldVersions);
        services.AddSingleton(_fieldOptions);
        services.AddSingleton(_unitOfWork);
        var provider = services.BuildServiceProvider();

        var handler = new BackfillFieldDefinitionsCommandHandler(
            _customFields,
            _fieldDefinitions,
            _currentUser,
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<BackfillFieldDefinitionsCommandHandler>.Instance,
            _l,
            _bundleBuilder,
            rlsElevation
        );

        bool elevatedDuringRead = false;
        _customFields
            .GetAllLiveIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                elevatedDuringRead =
                    rlsElevation.IsElevated
                    && rlsElevation.CurrentReason == RlsElevationReason.PlatformCrossTenant;
                return new List<CustomField>();
            });

        var result = await handler.Handle(
            new BackfillFieldDefinitionsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        elevatedDuringRead.Should().BeTrue();
        rlsElevation.IsElevated.Should().BeFalse();
    }
}
