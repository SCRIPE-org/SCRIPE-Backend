using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace CustomFields.Application.Tests.Commands;

using Entity = CustomFields.Domain.Entities.CustomField;

/// <summary>
/// Wave 2 Step 2.1 Task 9: pins Create and Update to reject the exact same
/// invalid Options submission identically, now that both route through the
/// ONE shared SelectOptionsOwnership.ValidateOptionsOwnership method instead
/// of each keeping its own hand-written copy of the same two checks.
///
/// The pre-plan analysis flagged CreateCustomFieldCommandHandler.ValidateOptions
/// and UpdateCustomFieldCommandHandler's former inline duplicate as a
/// "confirmed, already-live drift" -- re-verified against the REAL current
/// source before this task changed anything: both were already
/// byte-for-byte behaviorally identical (same ErrorCodes, same localization
/// keys, same conditions), so this test's job is guarding against the
/// FUTURE drift a second hand-copy of the same rule always risks, not
/// proving a currently-reproducible bug is fixed -- see task-9-report.md
/// for the full before/after comparison.
/// </summary>
public sealed class CustomFieldOptionsOwnershipDriftTests
{
    /// <summary>
    /// An ICurrentUser holding exactly the definition permissions the handler now re-checks.
    ///
    /// <para>
    /// Added when definition CRUD gained the defence-in-depth permission check its sibling value
    /// handlers already had. A substituted ICurrentUser denies by default, so before that check existed
    /// these tests passed while holding nothing -- precisely the signal the P-7 harness exists to
    /// produce. Granting only the permissions under test keeps that signal alive for the next guard.
    /// </para>
    /// </summary>
    private static ICurrentUser PermittedUser(Guid? tenantId = null)
    {
        var user = Substitute.For<ICurrentUser>();
        user.TenantId.Returns(tenantId);
        user.HasPermission("custom-fields.update").Returns(true);
        user.HasPermission("custom-fields.delete").Returns(true);
        return user;
    }

    private const string EntityTypeKey = "contacts.person";
    private const string FieldKey = "shirt_size";

    private static IValueTypeHandlerRegistry BuildRegistry(ILocalizer l) =>
        new ValueTypeHandlerRegistry(
            new IValueTypeHandler[]
            {
                new TextValueTypeHandler(l, NullLogger<TextValueTypeHandler>.Instance),
                new NumberValueTypeHandler(l),
                new BooleanValueTypeHandler(l),
                new DateValueTypeHandler(l),
                new SelectValueTypeHandler(l),
            }
        );

    private static ILocalizer BuildLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l["customFields.optionsRequired"].Returns("Options are required for a Select field.");
        l["customFields.optionsNotAllowed"]
            .Returns("Options are not allowed for a non-Select field.");
        return l;
    }

    private static async Task<Result<string>> RunCreateAsync(
        CustomFieldValueType valueType,
        string? options,
        ILocalizer l,
        IValueTypeHandlerRegistry registry
    )
    {
        var entityTypes = Substitute.For<IEntityTypeRegistry>();
        entityTypes.IsRegistered(EntityTypeKey).Returns(true);
        // Unlimited (-1) so the quota check (which runs BEFORE the options-ownership
        // check in Handle) never short-circuits before the check this test exists to
        // pin -- same convention CreateCustomFieldCommandHandlerTests uses.
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        var handler = new CreateCustomFieldCommandHandler(
            Substitute.For<ICustomFieldRepository>(),
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<ICustomFieldsUnitOfWork>(),
            entityTypes,
            l,
            featureChecker,
            Substitute.For<IFieldDefinitionRepository>(),
            Substitute.For<IFieldVersionRepository>(),
            Substitute.For<IFieldOptionRepository>(),
            // Real builder (not a substitute): the happy-path theory case below
            // reaches this call, and an unconfigured Substitute<...>.Build(...)
            // would return null and NullReferenceException before the handler
            // ever gets to return a Result.
            new FieldDefinitionBundleBuilder(registry),
            registry,
            Substitute.For<IFieldGroupRepository>(),
            Substitute.For<IFieldRestrictionQuery>(),
            CustomFieldScopePolicyTestDouble.AllowManagement()
        );

        var command = new CreateCustomFieldCommand(
            EntityTypeKey,
            FieldKey,
            "Shirt Size",
            null,
            null,
            null,
            valueType,
            false,
            options,
            0,
            false
        );

        return await handler.Handle(command, CancellationToken.None);
    }

    private static async Task<Result> RunUpdateAsync(
        CustomFieldValueType valueType,
        string? options,
        ILocalizer l,
        IValueTypeHandlerRegistry registry
    )
    {
        var repository = Substitute.For<ICustomFieldRepository>();
        var existingId = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = existingId,
            EntityTypeKey = EntityTypeKey,
            Key = FieldKey,
            LabelEn = "Shirt Size",
            ValueType = valueType,
        };
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("encrypted-id").Returns(existingId);
        repository.GetByIdAsync(existingId, Arg.Any<CancellationToken>()).Returns(existingEntity);

        var handler = new UpdateCustomFieldCommandHandler(
            repository,
            Substitute.For<IFieldDefinitionRepository>(),
            Substitute.For<IFieldVersionRepository>(),
            Substitute.For<IFieldOptionRepository>(),
            idEncryption,
            Substitute.For<ICustomFieldsUnitOfWork>(),
            PermittedUser(),
            l,
            registry,
            Substitute.For<IFieldGroupRepository>(),
            Substitute.For<IEntityTypeRegistry>(),
            Substitute.For<IFieldRestrictionQuery>(),
            Substitute.For<IFieldVisibilityRuleLoader>(),
            CustomFieldScopePolicyTestDouble.AllowManagement()
        );

        var command = new UpdateCustomFieldCommand(
            "encrypted-id",
            "Shirt Size",
            null,
            null,
            null,
            false,
            options,
            0,
            true
        );

        return await handler.Handle(command, CancellationToken.None);
    }

    [Theory]
    // Select with no Options -- both must reject with ErrorCodes.Required.
    [InlineData(CustomFieldValueType.Select, null)]
    [InlineData(CustomFieldValueType.Select, "")]
    [InlineData(CustomFieldValueType.Select, "   ")]
    // Non-Select carrying Options -- both must reject with ErrorCodes.InvalidFormat.
    [InlineData(CustomFieldValueType.Text, "a\nb")]
    [InlineData(CustomFieldValueType.Number, "1\n2")]
    public async Task CreateAndUpdate_ShouldRejectTheSameInvalidOptionsSubmission_Identically(
        CustomFieldValueType valueType,
        string? options
    )
    {
        var l = BuildLocalizer();
        var registry = BuildRegistry(l);

        var createResult = await RunCreateAsync(valueType, options, l, registry);
        var updateResult = await RunUpdateAsync(valueType, options, l, registry);

        createResult.IsSuccess.Should().BeFalse();
        updateResult.IsSuccess.Should().BeFalse();

        // Same failure, same error code, same message -- the exact drift the
        // pre-plan analysis flagged as a risk between these two handlers.
        createResult.Error.Code.Should().Be(updateResult.Error.Code);
        createResult.Error.Message.Should().Be(updateResult.Error.Message);
        createResult.Error.Type.Should().Be(updateResult.Error.Type);
    }

    [Theory]
    // Select WITH options, and non-Select WITHOUT options, are both valid --
    // neither handler should reject these (proves the pinning test above isn't
    // vacuously true by rejecting everything).
    [InlineData(CustomFieldValueType.Select, "Small\nMedium")]
    [InlineData(CustomFieldValueType.Text, null)]
    public async Task CreateAndUpdate_ShouldBothAcceptTheSameValidOptionsSubmission(
        CustomFieldValueType valueType,
        string? options
    )
    {
        var l = BuildLocalizer();
        var registry = BuildRegistry(l);

        var createResult = await RunCreateAsync(valueType, options, l, registry);
        var updateResult = await RunUpdateAsync(valueType, options, l, registry);

        // Both fixtures fully wire the happy path (unlimited quota, no existing
        // key, no existing twin) -- neither call is rejected on the
        // Options-ownership check, proving the pinning test above isn't
        // vacuously true by rejecting everything regardless of input.
        createResult.IsSuccess.Should().BeTrue();
        updateResult.IsSuccess.Should().BeTrue();
    }
}
