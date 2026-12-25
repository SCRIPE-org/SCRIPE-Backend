using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Commands;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Providers;
using NSubstitute;

namespace CustomFields.Application.Tests.Commands;

/// <summary>
/// Wave 1 Step 1.5 Part A, Task 5: closes the zero-coverage gap Task 4's review flagged
/// (Minor finding) for <see cref="SweepOrphanedFieldDefinitionTwinsCommandHandler"/>. This
/// handler is deliberately simple -- one-directional, no batching (see its own doc comment) --
/// so plain NSubstitute mocking (this module's usual convention, same as
/// <see cref="BackfillFieldDefinitionsCommandHandlerTests"/>) is sufficient; no
/// IServiceScopeFactory/ServiceCollection machinery is needed here (contrast with the
/// batched <see cref="RepairFieldDefinitionTwinsCommandHandlerTests"/>).
/// </summary>
public sealed class SweepOrphanedFieldDefinitionTwinsCommandHandlerTests
{
    private readonly ICustomFieldRepository _customFields =
        Substitute.For<ICustomFieldRepository>();
    private readonly IFieldDefinitionRepository _fieldDefinitions =
        Substitute.For<IFieldDefinitionRepository>();
    private readonly ICustomFieldsUnitOfWork _unitOfWork =
        Substitute.For<ICustomFieldsUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly SweepOrphanedFieldDefinitionTwinsCommandHandler _handler;

    public SweepOrphanedFieldDefinitionTwinsCommandHandlerTests()
    {
        _handler = new SweepOrphanedFieldDefinitionTwinsCommandHandler(
            _customFields,
            _fieldDefinitions,
            _unitOfWork,
            _currentUser,
            _l
        );

        _currentUser.IsSuperAdmin.Returns(true);
        _customFields
            .GetAllDeletedIdsIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Guid>());
        _fieldDefinitions
            .GetByIdsIgnoringTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldDefinition>());
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(0));
    }

    private static FieldDefinition Twin(Guid id, Guid? tenantId = null) =>
        new()
        {
            Id = id,
            TenantId = tenantId,
            EntityTypeKey = "contacts.person",
            StableKey = "shirt_size",
            LabelEn = "Shirt Size",
            Status = FieldDefinitionStatus.Published,
        };

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenNotSuperAdmin()
    {
        _currentUser.IsSuperAdmin.Returns(false);

        var result = await _handler.Handle(
            new SweepOrphanedFieldDefinitionTwinsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _customFields
            .DidNotReceive()
            .GetAllDeletedIdsIgnoringTenantAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnEmptyResult_AndSkipTwinLookupAndSave_WhenNoSoftDeletedSourcesExist()
    {
        // deletedSourceIds.Count == 0 is a deliberate short-circuit in the handler --
        // no point calling GetByIdsIgnoringTenantAsync (or SaveChangesAsync) with an
        // empty id set.
        var result = await _handler.Handle(
            new SweepOrphanedFieldDefinitionTwinsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.TwinsSweptCount.Should().Be(0);
        result.Value.TwinsSweptIds.Should().BeEmpty();
        await _fieldDefinitions
            .DidNotReceive()
            .GetByIdsIgnoringTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldSweepExactlyTheOrphanedPopulation_SoftDeletedSourceWithNonDeletedTwin()
    {
        // Two soft-deleted CustomField sources: one (orphanedId) still has a live
        // (non-deleted) FieldDefinition twin -- the exact D28 orphan population this
        // handler exists to close. The other (alreadySweptId) was already swept by a
        // prior run: GetByIdsIgnoringTenantAsync's own doc comment says it excludes
        // already-deleted twins, so the repository mock here simulates that by simply
        // not including it in the returned twin list -- proving a re-run "leaves
        // everything else [already handled] untouched" rather than erroring on it.
        var orphanedId = Guid.NewGuid();
        var alreadySweptId = Guid.NewGuid();
        _customFields
            .GetAllDeletedIdsIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { orphanedId, alreadySweptId });

        var orphanedTwin = Twin(orphanedId);
        _fieldDefinitions
            .GetByIdsIgnoringTenantAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids =>
                    ids.Count == 2 && ids.Contains(orphanedId) && ids.Contains(alreadySweptId)
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldDefinition> { orphanedTwin });

        var result = await _handler.Handle(
            new SweepOrphanedFieldDefinitionTwinsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.TwinsSweptCount.Should().Be(1);
        result.Value.TwinsSweptIds.Should().BeEquivalentTo(new[] { orphanedId });
        _fieldDefinitions.Received(1).SoftDeleteWithConcurrencyToken(orphanedTwin);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldSweepEveryReturnedTwin_AndOnlyThoseTwins_WhenMultipleOrphansExist()
    {
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        _customFields
            .GetAllDeletedIdsIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Guid> { firstId, secondId });
        var firstTwin = Twin(firstId);
        var secondTwin = Twin(secondId);
        _fieldDefinitions
            .GetByIdsIgnoringTenantAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<FieldDefinition> { firstTwin, secondTwin });

        var result = await _handler.Handle(
            new SweepOrphanedFieldDefinitionTwinsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.TwinsSweptCount.Should().Be(2);
        result.Value.TwinsSweptIds.Should().BeEquivalentTo(new[] { firstId, secondId });
        _fieldDefinitions.Received(1).SoftDeleteWithConcurrencyToken(firstTwin);
        _fieldDefinitions.Received(1).SoftDeleteWithConcurrencyToken(secondTwin);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void SweepOrphanedTwinsPermission_IsPlatformOnly()
    {
        // Step 1.2's own final-review lesson (commit 4c70fb41): a cross-tenant,
        // SuperAdmin-only data-migration permission missing PlatformOnly: true gets
        // auto-granted to every tenant with the module enabled by
        // TenantPermissionManager -- the in-handler IsSuperAdmin check still blocks
        // misuse, but every tenant's permission catalog would carry an operation that
        // always 403s for them. A dedicated test against the real registration (not
        // just a one-time reviewer read) is what actually prevents this regressing.
        var permission = new CustomFieldsPermissionProvider()
            .GetPermissions()
            .Single(p => p.Resource == "custom-fields" && p.Action == "sweep-orphaned-twins");

        permission.PlatformOnly.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ShouldOpenPlatformCrossTenantRlsElevation_AndDisposeOnExit()
    {
        var rlsElevation = new RlsElevationScope();
        var handler = new SweepOrphanedFieldDefinitionTwinsCommandHandler(
            _customFields,
            _fieldDefinitions,
            _unitOfWork,
            _currentUser,
            _l,
            rlsElevation
        );

        bool elevatedDuringRead = false;
        _customFields
            .GetAllDeletedIdsIgnoringTenantAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                elevatedDuringRead =
                    rlsElevation.IsElevated
                    && rlsElevation.CurrentReason == RlsElevationReason.PlatformCrossTenant;
                return Array.Empty<Guid>();
            });

        var result = await handler.Handle(
            new SweepOrphanedFieldDefinitionTwinsCommand(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        elevatedDuringRead.Should().BeTrue();
        rlsElevation.IsElevated.Should().BeFalse();
    }
}
