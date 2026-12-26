using System.Linq.Expressions;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Application.FieldVersions;
using CustomFields.Application.OptionSets;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Refusal coverage for the null-tenant ownership guard on twelve CustomFields handlers that were
/// touched by this morning's fix (splitting <c>TenantId.HasValue &amp;&amp; mismatch</c> into a real
/// tenant-match branch and a separate <c>else if (!IsSuperAdmin)</c> branch for a caller with no
/// tenant claim at all).
///
/// <para>
/// <b>Every one of these is NotFound, not Forbidden, on purpose.</b> Each handler treats a
/// platform-owned row a non-Super-Admin platform-context caller cannot touch the same way it treats a
/// row that does not exist -- a Forbidden would confirm the row exists. That is why none of these
/// carry <c>[AuthorizationRefusal]</c>: <see cref="AuthorizationSurfaceScanner"/> only flags a type as
/// <c>ProducesRefusal</c> when it calls <c>Error.Forbidden</c>/<c>Forbid()</c> directly, and these
/// twelve never do for THIS guard (a few call it for an unrelated <c>IsSystemManaged</c> check, but
/// that call lives in <c>OptionSetRefusals.SystemManaged</c>, a helper type the scanner does not
/// attribute back to its caller). They land in <c>ScopeOnlyDecisions</c> instead.
/// </para>
///
/// <para>
/// <b>Every guard is paired.</b> A refusal test alone cannot distinguish "the ownership guard fired"
/// from "the handler refuses everything" -- so each negative test is paired with a Super Admin driving
/// the exact same request all the way to <c>Result.Success</c>. Reaching success (rather than merely
/// "some other error") is the point: it is the only way to know the guard, and nothing after it, is
/// what stood in the way.
/// </para>
/// </summary>
public sealed class CustomFieldsOwnershipRefusalTests
{
    private readonly PassthroughLocalizer _l = new();
    private readonly FakeIdEncryptionService _enc = new();

    // ── Field groups ────────────────────────────────────────────────────────────

    private (
        DeleteFieldGroupCommandHandler Handler,
        IFieldGroupRepository Groups,
        IFieldDefinitionRepository Definitions,
        ICustomFieldsUnitOfWork UnitOfWork
    ) BuildDeleteFieldGroup(ICurrentUser caller)
    {
        var groups = Substitute.For<IFieldGroupRepository>();
        var definitions = Substitute.For<IFieldDefinitionRepository>();
        var uow = Substitute.For<ICustomFieldsUnitOfWork>();
        var handler = new DeleteFieldGroupCommandHandler(
            groups,
            definitions,
            _enc,
            uow,
            caller,
            _l
        );
        return (handler, groups, definitions, uow);
    }

    [Fact]
    public async Task DeleteFieldGroup_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var (handler, groups, _, _) = BuildDeleteFieldGroup(FakeCurrentUser.Authenticated());
        var group = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            EntityTypeKey = "contacts.person",
        };
        groups.GetByIdAsync(group.Id, Arg.Any<CancellationToken>()).Returns(group);

        var result = await handler.Handle(
            new DeleteFieldGroupCommand(group.Id.ToString()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task DeleteFieldGroup_ShouldAllow_WhenCallerHasNoTenantClaimButIsSuperAdmin()
    {
        var (handler, groups, definitions, _) = BuildDeleteFieldGroup(FakeCurrentUser.SuperAdmin());
        var group = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            EntityTypeKey = "contacts.person",
        };
        groups.GetByIdAsync(group.Id, Arg.Any<CancellationToken>()).Returns(group);
        definitions
            .GetByFieldGroupIdIgnoringTenantAsync(group.Id, Arg.Any<CancellationToken>())
            .Returns(new List<FieldDefinition>());

        var result = await handler.Handle(
            new DeleteFieldGroupCommand(group.Id.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
    }

    private (
        ReorderFieldGroupsCommandHandler Handler,
        IFieldGroupRepository Groups,
        ICustomFieldsUnitOfWork UnitOfWork
    ) BuildReorderFieldGroups(ICurrentUser caller)
    {
        var groups = Substitute.For<IFieldGroupRepository>();
        var uow = Substitute.For<ICustomFieldsUnitOfWork>();
        var handler = new ReorderFieldGroupsCommandHandler(groups, _enc, uow, caller, _l);
        return (handler, groups, uow);
    }

    [Fact]
    public async Task ReorderFieldGroups_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var (handler, groups, _) = BuildReorderFieldGroups(FakeCurrentUser.Authenticated());
        var group = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            EntityTypeKey = "contacts.person",
        };
        groups
            .FindAsync(Arg.Any<Expression<Func<FieldGroup, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<FieldGroup> { group });

        var result = await handler.Handle(
            new ReorderFieldGroupsCommand([new FieldGroupReorderItem(group.Id.ToString(), 5)]),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task ReorderFieldGroups_ShouldAllow_WhenCallerHasNoTenantClaimButIsSuperAdmin()
    {
        var (handler, groups, uow) = BuildReorderFieldGroups(FakeCurrentUser.SuperAdmin());
        var group = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            EntityTypeKey = "contacts.person",
        };
        groups
            .FindAsync(Arg.Any<Expression<Func<FieldGroup, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new List<FieldGroup> { group });

        var result = await handler.Handle(
            new ReorderFieldGroupsCommand([new FieldGroupReorderItem(group.Id.ToString(), 5)]),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        group.SortOrder.Should().Be(5);
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Dedicated coverage for THIS gate. UpdateFieldGroupCommandHandlerTests already repairs the
    // module's own fixture (Handle_ShouldAllowSystemPrincipalToUpdatePlatformGroup), but that suite
    // cannot be referenced from here, so this completeness gate needs its own proof independently.
    private (
        UpdateFieldGroupCommandHandler Handler,
        IFieldGroupRepository Groups,
        ICustomFieldsUnitOfWork UnitOfWork
    ) BuildUpdateFieldGroup(ICurrentUser caller)
    {
        var groups = Substitute.For<IFieldGroupRepository>();
        var uow = Substitute.For<ICustomFieldsUnitOfWork>();
        var handler = new UpdateFieldGroupCommandHandler(groups, _enc, uow, caller, _l);
        return (handler, groups, uow);
    }

    [Fact]
    public async Task UpdateFieldGroup_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var (handler, groups, _) = BuildUpdateFieldGroup(FakeCurrentUser.Authenticated());
        var group = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            EntityTypeKey = "contacts.person",
        };
        groups.GetByIdAsync(group.Id, Arg.Any<CancellationToken>()).Returns(group);

        var result = await handler.Handle(
            new UpdateFieldGroupCommand(group.Id.ToString(), "New Label", null, 1),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task UpdateFieldGroup_ShouldAllow_WhenCallerHasNoTenantClaimButIsSuperAdmin()
    {
        var (handler, groups, uow) = BuildUpdateFieldGroup(FakeCurrentUser.SuperAdmin());
        var group = new FieldGroup
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            EntityTypeKey = "contacts.person",
        };
        groups.GetByIdAsync(group.Id, Arg.Any<CancellationToken>()).Returns(group);

        var result = await handler.Handle(
            new UpdateFieldGroupCommand(group.Id.ToString(), "New Label", null, 1),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        group.LabelEn.Should().Be("New Label");
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── Field versions (read) ───────────────────────────────────────────────────

    private (
        GetFieldVersionsQueryHandler Handler,
        ICustomFieldRepository Fields,
        IFieldDefinitionRepository Definitions
    ) BuildGetFieldVersions(ICurrentUser caller)
    {
        var fields = Substitute.For<ICustomFieldRepository>();
        var definitions = Substitute.For<IFieldDefinitionRepository>();
        var versions = Substitute.For<IFieldVersionRepository>();
        var options = Substitute.For<IFieldOptionRepository>();
        var rules = Substitute.For<IFieldVisibilityRuleRepository>();
        var handler = new GetFieldVersionsQueryHandler(
            fields,
            definitions,
            versions,
            options,
            rules,
            _enc,
            caller,
            _l
        );
        return (handler, fields, definitions);
    }

    [Fact]
    public async Task GetFieldVersions_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var (handler, fields, _) = BuildGetFieldVersions(FakeCurrentUser.Authenticated());
        var field = new CustomField
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            EntityTypeKey = "contacts.person",
            Key = "k",
        };
        fields.GetByIdAsync(field.Id, Arg.Any<CancellationToken>()).Returns(field);

        var result = await handler.Handle(
            new GetFieldVersionsQuery(field.Id.ToString()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task GetFieldVersions_ShouldAllow_WhenCallerHasNoTenantClaimButIsSuperAdmin()
    {
        var (handler, fields, definitions) = BuildGetFieldVersions(FakeCurrentUser.SuperAdmin());
        var field = new CustomField
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            EntityTypeKey = "contacts.person",
            Key = "k",
        };
        fields.GetByIdAsync(field.Id, Arg.Any<CancellationToken>()).Returns(field);
        definitions
            .FindAsync(
                Arg.Any<Expression<Func<FieldDefinition, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldDefinition>());

        var result = await handler.Handle(
            new GetFieldVersionsQuery(field.Id.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
    }

    // ── Option sets ──────────────────────────────────────────────────────────────

    private (
        CreateOptionSetVersionCommandHandler Handler,
        IOptionSetRepository Sets,
        IOptionSetVersionRepository Versions
    ) BuildCreateOptionSetVersion(ICurrentUser caller)
    {
        var sets = Substitute.For<IOptionSetRepository>();
        var versions = Substitute.For<IOptionSetVersionRepository>();
        var items = Substitute.For<IOptionSetItemRepository>();
        var uow = Substitute.For<ICustomFieldsUnitOfWork>();
        var handler = new CreateOptionSetVersionCommandHandler(
            sets,
            versions,
            items,
            _enc,
            uow,
            caller,
            _l
        );
        return (handler, sets, versions);
    }

    [Fact]
    public async Task CreateOptionSetVersion_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var (handler, sets, _) = BuildCreateOptionSetVersion(FakeCurrentUser.Authenticated());
        var set = new OptionSet
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            StableKey = "s",
        };
        sets.GetByIdAsync(set.Id, Arg.Any<CancellationToken>()).Returns(set);

        var result = await handler.Handle(
            new CreateOptionSetVersionCommand(
                set.Id.ToString(),
                [new OptionSetItemInput("k1", "Label 1")]
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task CreateOptionSetVersion_ShouldAllow_WhenCallerHasNoTenantClaimButIsSuperAdmin()
    {
        var (handler, sets, versions) = BuildCreateOptionSetVersion(FakeCurrentUser.SuperAdmin());
        var set = new OptionSet
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            StableKey = "s",
        };
        sets.GetByIdAsync(set.Id, Arg.Any<CancellationToken>()).Returns(set);
        versions.GetMaxVersionNumberAsync(set.Id, Arg.Any<CancellationToken>()).Returns(0);

        var result = await handler.Handle(
            new CreateOptionSetVersionCommand(
                set.Id.ToString(),
                [new OptionSetItemInput("k1", "Label 1")]
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
    }

    private (
        DeleteOptionSetCommandHandler Handler,
        IOptionSetRepository Sets,
        IOptionSetVersionRepository Versions
    ) BuildDeleteOptionSet(ICurrentUser caller)
    {
        var sets = Substitute.For<IOptionSetRepository>();
        var versions = Substitute.For<IOptionSetVersionRepository>();
        var uow = Substitute.For<ICustomFieldsUnitOfWork>();
        var handler = new DeleteOptionSetCommandHandler(sets, versions, _enc, uow, caller, _l);
        return (handler, sets, versions);
    }

    [Fact]
    public async Task DeleteOptionSet_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var (handler, sets, _) = BuildDeleteOptionSet(FakeCurrentUser.Authenticated());
        var set = new OptionSet
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            StableKey = "s",
        };
        sets.GetByIdAsync(set.Id, Arg.Any<CancellationToken>()).Returns(set);

        var result = await handler.Handle(
            new DeleteOptionSetCommand(set.Id.ToString()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task DeleteOptionSet_ShouldAllow_WhenCallerHasNoTenantClaimButIsSuperAdmin()
    {
        var (handler, sets, versions) = BuildDeleteOptionSet(FakeCurrentUser.SuperAdmin());
        var set = new OptionSet
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            StableKey = "s",
        };
        sets.GetByIdAsync(set.Id, Arg.Any<CancellationToken>()).Returns(set);
        versions
            .CountBoundFieldVersionsIgnoringTenantAsync(set.Id, Arg.Any<CancellationToken>())
            .Returns(0);

        var result = await handler.Handle(
            new DeleteOptionSetCommand(set.Id.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
    }

    private (
        GetOptionSetByIdQueryHandler Handler,
        IOptionSetRepository Sets,
        IOptionSetVersionRepository Versions,
        IOptionSetItemRepository Items
    ) BuildGetOptionSetById(ICurrentUser caller)
    {
        var sets = Substitute.For<IOptionSetRepository>();
        var versions = Substitute.For<IOptionSetVersionRepository>();
        var items = Substitute.For<IOptionSetItemRepository>();
        var handler = new GetOptionSetByIdQueryHandler(sets, versions, items, _enc, caller, _l);
        return (handler, sets, versions, items);
    }

    [Fact]
    public async Task GetOptionSetById_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var (handler, sets, _, _) = BuildGetOptionSetById(FakeCurrentUser.Authenticated());
        var set = new OptionSet
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            StableKey = "s",
        };
        sets.GetByIdAsync(set.Id, Arg.Any<CancellationToken>()).Returns(set);

        var result = await handler.Handle(
            new GetOptionSetByIdQuery(set.Id.ToString()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task GetOptionSetById_ShouldAllow_WhenCallerHasNoTenantClaimButIsSuperAdmin()
    {
        var (handler, sets, versions, items) = BuildGetOptionSetById(FakeCurrentUser.SuperAdmin());
        var set = new OptionSet
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            StableKey = "s",
        };
        sets.GetByIdAsync(set.Id, Arg.Any<CancellationToken>()).Returns(set);
        versions
            .GetBySetIdAsync(set.Id, Arg.Any<CancellationToken>())
            .Returns(new List<OptionSetVersion>());
        items
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<OptionSetItem>());

        var result = await handler.Handle(
            new GetOptionSetByIdQuery(set.Id.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
    }

    private (
        GetOptionSetVersionQueryHandler Handler,
        IOptionSetVersionRepository Versions,
        IOptionSetItemRepository Items
    ) BuildGetOptionSetVersion(ICurrentUser caller)
    {
        var versions = Substitute.For<IOptionSetVersionRepository>();
        var items = Substitute.For<IOptionSetItemRepository>();
        var handler = new GetOptionSetVersionQueryHandler(versions, items, _enc, caller, _l);
        return (handler, versions, items);
    }

    [Fact]
    public async Task GetOptionSetVersion_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var (handler, versions, _) = BuildGetOptionSetVersion(FakeCurrentUser.Authenticated());
        var version = new OptionSetVersion
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            OptionSetId = Guid.NewGuid(),
            VersionNumber = 1,
        };
        versions.GetByIdAsync(version.Id, Arg.Any<CancellationToken>()).Returns(version);

        var result = await handler.Handle(
            new GetOptionSetVersionQuery(version.Id.ToString()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task GetOptionSetVersion_ShouldAllow_WhenCallerHasNoTenantClaimButIsSuperAdmin()
    {
        var (handler, versions, items) = BuildGetOptionSetVersion(FakeCurrentUser.SuperAdmin());
        var version = new OptionSetVersion
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            OptionSetId = Guid.NewGuid(),
            VersionNumber = 1,
        };
        versions.GetByIdAsync(version.Id, Arg.Any<CancellationToken>()).Returns(version);
        items
            .GetByVersionIdAsync(version.Id, Arg.Any<CancellationToken>())
            .Returns(new List<OptionSetItem>());

        var result = await handler.Handle(
            new GetOptionSetVersionQuery(version.Id.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
    }

    private (
        PublishOptionSetVersionCommandHandler Handler,
        IOptionSetRepository Sets,
        IOptionSetVersionRepository Versions,
        IOptionSetItemRepository Items
    ) BuildPublishOptionSetVersion(ICurrentUser caller)
    {
        var sets = Substitute.For<IOptionSetRepository>();
        var versions = Substitute.For<IOptionSetVersionRepository>();
        var items = Substitute.For<IOptionSetItemRepository>();
        var uow = Substitute.For<ICustomFieldsUnitOfWork>();
        var clock = Substitute.For<IDateTimeProvider>();
        var handler = new PublishOptionSetVersionCommandHandler(
            sets,
            versions,
            items,
            _enc,
            uow,
            caller,
            clock,
            _l
        );
        return (handler, sets, versions, items);
    }

    [Fact]
    public async Task PublishOptionSetVersion_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var (handler, _, versions, _) = BuildPublishOptionSetVersion(
            FakeCurrentUser.Authenticated()
        );
        var version = new OptionSetVersion
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            OptionSetId = Guid.NewGuid(),
            VersionNumber = 1,
            Status = FieldVersionStatus.Draft,
        };
        versions.GetByIdAsync(version.Id, Arg.Any<CancellationToken>()).Returns(version);

        var result = await handler.Handle(
            new PublishOptionSetVersionCommand(version.Id.ToString()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
        // The unstubbed _sets.GetByIdAsync also returns null and would independently produce a
        // NotFound (on the SET, not the version) even with the guard removed -- caught by
        // mutation-testing this test against the handler with the guard commented out, which
        // stayed green until this line was added. Pinning the message to VersionEntity, the
        // guard's own refusal, is what makes this assertion about the guard rather than about
        // "the handler returns NotFound somehow".
        // "optionSetVersion", not "optionSet" -- OptionSetRefusals.VersionEntity/SetEntity are
        // internal to CustomFields.Application with no InternalsVisibleTo grant to this project,
        // so the literal is the only way to reference the guard's specific message from here.
        result.Error!.Message.Should().Be("optionSetVersion not found");
    }

    [Fact]
    public async Task PublishOptionSetVersion_ShouldAllow_WhenCallerHasNoTenantClaimButIsSuperAdmin()
    {
        var (handler, sets, versions, items) = BuildPublishOptionSetVersion(
            FakeCurrentUser.SuperAdmin()
        );
        var set = new OptionSet
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            StableKey = "s",
        };
        var version = new OptionSetVersion
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            OptionSetId = set.Id,
            VersionNumber = 1,
            Status = FieldVersionStatus.Draft,
        };
        versions.GetByIdAsync(version.Id, Arg.Any<CancellationToken>()).Returns(version);
        sets.GetByIdAsync(set.Id, Arg.Any<CancellationToken>()).Returns(set);
        // Must be non-empty: an empty item list refuses to publish for an unrelated reason
        // (customFields.optionSets.itemsRequired), which would confound this guard's own evidence.
        items
            .GetByVersionIdAsync(version.Id, Arg.Any<CancellationToken>())
            .Returns(
                new List<OptionSetItem>
                {
                    new()
                    {
                        Id = Guid.NewGuid(),
                        Key = "k1",
                        LabelEn = "Label 1",
                    },
                }
            );
        versions
            .GetPublishedBySetIdAsync(set.Id, Arg.Any<CancellationToken>())
            .Returns(new List<OptionSetVersion>());

        var result = await handler.Handle(
            new PublishOptionSetVersionCommand(version.Id.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        version.Status.Should().Be(FieldVersionStatus.Published);
    }

    private (
        UnbindOptionSetCommandHandler Handler,
        IFieldVersionRepository FieldVersions,
        IFieldOptionRepository FieldOptions
    ) BuildUnbindOptionSet(ICurrentUser caller)
    {
        var fieldVersions = Substitute.For<IFieldVersionRepository>();
        var fieldOptions = Substitute.For<IFieldOptionRepository>();
        var uow = Substitute.For<ICustomFieldsUnitOfWork>();
        var handler = new UnbindOptionSetCommandHandler(
            fieldVersions,
            fieldOptions,
            _enc,
            uow,
            caller,
            _l
        );
        return (handler, fieldVersions, fieldOptions);
    }

    [Fact]
    public async Task UnbindOptionSet_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var (handler, fieldVersions, _) = BuildUnbindOptionSet(FakeCurrentUser.Authenticated());
        var fieldVersion = new FieldVersion
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            FieldDefinitionId = Guid.NewGuid(),
            OptionSetVersionId = Guid.NewGuid(),
            Status = FieldVersionStatus.Draft,
        };
        fieldVersions
            .GetByIdAsync(fieldVersion.Id, Arg.Any<CancellationToken>())
            .Returns(fieldVersion);

        var result = await handler.Handle(
            new UnbindOptionSetCommand(fieldVersion.Id.ToString()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task UnbindOptionSet_ShouldAllow_WhenCallerHasNoTenantClaimButIsSuperAdmin()
    {
        var (handler, fieldVersions, fieldOptions) = BuildUnbindOptionSet(
            FakeCurrentUser.SuperAdmin()
        );
        var fieldVersion = new FieldVersion
        {
            // Draft, deliberately: Published routes through the open-draft-sibling lookup, which is
            // an unrelated conflict guard this test has no reason to also exercise.
            Id = Guid.NewGuid(),
            TenantId = null,
            FieldDefinitionId = Guid.NewGuid(),
            OptionSetVersionId = Guid.NewGuid(),
            Status = FieldVersionStatus.Draft,
        };
        fieldVersions
            .GetByIdAsync(fieldVersion.Id, Arg.Any<CancellationToken>())
            .Returns(fieldVersion);
        fieldOptions
            .GetByVersionIdsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldOption>());

        var result = await handler.Handle(
            new UnbindOptionSetCommand(fieldVersion.Id.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        fieldVersion.OptionSetVersionId.Should().BeNull();
    }

    private (UpdateOptionSetCommandHandler Handler, IOptionSetRepository Sets) BuildUpdateOptionSet(
        ICurrentUser caller
    )
    {
        var sets = Substitute.For<IOptionSetRepository>();
        var uow = Substitute.For<ICustomFieldsUnitOfWork>();
        var handler = new UpdateOptionSetCommandHandler(sets, _enc, uow, caller, _l);
        return (handler, sets);
    }

    [Fact]
    public async Task UpdateOptionSet_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var (handler, sets) = BuildUpdateOptionSet(FakeCurrentUser.Authenticated());
        var set = new OptionSet
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            StableKey = "s",
        };
        sets.GetByIdAsync(set.Id, Arg.Any<CancellationToken>()).Returns(set);

        var result = await handler.Handle(
            new UpdateOptionSetCommand(set.Id.ToString(), "New Label", null, null),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task UpdateOptionSet_ShouldAllow_WhenCallerHasNoTenantClaimButIsSuperAdmin()
    {
        var (handler, sets) = BuildUpdateOptionSet(FakeCurrentUser.SuperAdmin());
        var set = new OptionSet
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            StableKey = "s",
        };
        sets.GetByIdAsync(set.Id, Arg.Any<CancellationToken>()).Returns(set);

        var result = await handler.Handle(
            new UpdateOptionSetCommand(set.Id.ToString(), "New Label", null, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        set.LabelEn.Should().Be("New Label");
    }

    private (
        UpdateOptionSetVersionCommandHandler Handler,
        IOptionSetRepository Sets,
        IOptionSetVersionRepository Versions,
        IOptionSetItemRepository Items
    ) BuildUpdateOptionSetVersion(ICurrentUser caller)
    {
        var sets = Substitute.For<IOptionSetRepository>();
        var versions = Substitute.For<IOptionSetVersionRepository>();
        var items = Substitute.For<IOptionSetItemRepository>();
        var uow = Substitute.For<ICustomFieldsUnitOfWork>();
        var handler = new UpdateOptionSetVersionCommandHandler(
            sets,
            versions,
            items,
            _enc,
            uow,
            caller,
            _l
        );
        return (handler, sets, versions, items);
    }

    [Fact]
    public async Task UpdateOptionSetVersion_ShouldRefuse_WhenCallerHasNoTenantClaimAndIsNotSuperAdmin()
    {
        var (handler, _, versions, _) = BuildUpdateOptionSetVersion(
            FakeCurrentUser.Authenticated()
        );
        var version = new OptionSetVersion
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            OptionSetId = Guid.NewGuid(),
            VersionNumber = 1,
            Status = FieldVersionStatus.Draft,
        };
        versions.GetByIdAsync(version.Id, Arg.Any<CancellationToken>()).Returns(version);

        var result = await handler.Handle(
            new UpdateOptionSetVersionCommand(
                version.Id.ToString(),
                [new OptionSetItemInput("k1", "Label 1")]
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
        // Same mutation-testing finding as PublishOptionSetVersion's refusal test just above:
        // the unstubbed _sets.GetByIdAsync independently returns NotFound on the SET, so without
        // pinning the message to VersionEntity this assertion would stay green even with the
        // guard removed.
        // "optionSetVersion", not "optionSet" -- OptionSetRefusals.VersionEntity/SetEntity are
        // internal to CustomFields.Application with no InternalsVisibleTo grant to this project,
        // so the literal is the only way to reference the guard's specific message from here.
        result.Error!.Message.Should().Be("optionSetVersion not found");
    }

    [Fact]
    public async Task UpdateOptionSetVersion_ShouldAllow_WhenCallerHasNoTenantClaimButIsSuperAdmin()
    {
        var (handler, sets, versions, items) = BuildUpdateOptionSetVersion(
            FakeCurrentUser.SuperAdmin()
        );
        var set = new OptionSet
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            StableKey = "s",
        };
        var version = new OptionSetVersion
        {
            Id = Guid.NewGuid(),
            TenantId = null,
            OptionSetId = set.Id,
            VersionNumber = 1,
            Status = FieldVersionStatus.Draft,
        };
        versions.GetByIdAsync(version.Id, Arg.Any<CancellationToken>()).Returns(version);
        sets.GetByIdAsync(set.Id, Arg.Any<CancellationToken>()).Returns(set);
        items
            .GetByVersionIdIncludingDeletedAsync(version.Id, Arg.Any<CancellationToken>())
            .Returns(new List<OptionSetItem>());

        var result = await handler.Handle(
            new UpdateOptionSetVersionCommand(
                version.Id.ToString(),
                [new OptionSetItemInput("k1", "Label 1")]
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
    }
}
