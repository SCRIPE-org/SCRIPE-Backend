using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Commands;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;
using NSubstitute;

namespace Hrms.Application.Tests.Commands;

using Entity = Hrms.Domain.Entities.StaffAssignment;

public sealed class UpdateStaffAssignmentCommandHandlerTests
{
    private readonly IStaffAssignmentRepository _repository =
        Substitute.For<IStaffAssignmentRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly IStaffReader _staffReader = Substitute.For<IStaffReader>();
    private readonly IEntityTypeRegistry _entityTypes = Substitute.For<IEntityTypeRegistry>();
    private readonly IEntityExistenceRegistry _entityExistence =
        Substitute.For<IEntityExistenceRegistry>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IStaffMemberRepository _staffRepository =
        Substitute.For<IStaffMemberRepository>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly Guid _defaultTenantId = Guid.NewGuid();
    private readonly Guid _staff1Id = Guid.NewGuid();
    private readonly Guid _staff2Id = Guid.NewGuid();
    private readonly UpdateStaffAssignmentCommandHandler _handler;

    public UpdateStaffAssignmentCommandHandlerTests()
    {
        _currentUser.TenantId.Returns(_defaultTenantId);
        _idEncryption.TryDecrypt("stf_1").Returns(_staff1Id);
        _idEncryption.TryDecrypt("stf_2").Returns(_staff2Id);
        _staffRepository
            .GetByIdAsync(_staff1Id, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = _staff1Id, TenantId = _defaultTenantId });
        _staffRepository
            .GetByIdAsync(_staff2Id, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = _staff2Id, TenantId = _defaultTenantId });
        _staffReader
            .GetByIdAsync(_defaultTenantId, _staff1Id, Arg.Any<CancellationToken>())
            .Returns(
                new StaffSummary(
                    _staff1Id,
                    _defaultTenantId,
                    "Test Staff",
                    "test@example.com",
                    true
                )
            );
        _staffReader
            .GetByIdAsync(_defaultTenantId, _staff2Id, Arg.Any<CancellationToken>())
            .Returns(
                new StaffSummary(
                    _staff2Id,
                    _defaultTenantId,
                    "Test Staff",
                    "test@example.com",
                    true
                )
            );
        _entityExistence
            .ExistsAsync(
                "organization.site",
                Arg.Any<Guid>(),
                _defaultTenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _scopeResolver
            .HasTenantWideScopeAsync(
                Arg.Any<Guid>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _scopeResolver
            .CanAccessBranchAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                "branches.scope-override",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        // A single fake OrganizationCore-owned type so OrganizationUnitValidator has
        // something to iterate -- individual tests stub IEntityExistenceRegistry per case.
        _entityTypes
            .GetAll()
            .Returns([
                new EntityTypeItem(
                    "organization.site",
                    "OrganizationCore",
                    "Site",
                    "الموقع",
                    "sites"
                ),
            ]);

        _handler = new UpdateStaffAssignmentCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _staffReader,
            _entityTypes,
            _entityExistence,
            _l,
            _currentUser,
            _staffRepository,
            _scopeResolver
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenAssignmentIsUpdatedSuccessfully()
    {
        // Arrange
        var id = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = _defaultTenantId,
            StaffMemberId = "stf_1",
            OrganizationUnitId = "site_9",
            AssignmentType = "Primary",
            ValidFrom = new DateTime(2025, 3, 1),
            ValidTo = null,
        };

        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _idEncryption.TryDecrypt("site_12").Returns(Guid.NewGuid());
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var command = new UpdateStaffAssignmentCommand(
            "enc-id",
            "stf_2",
            "site_12",
            "Secondary",
            new DateTime(2025, 9, 1),
            new DateTime(2026, 6, 30)
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        existing.StaffMemberId.Should().Be("stf_2");
        existing.OrganizationUnitId.Should().Be("site_12");
        existing.AssignmentType.Should().Be("Secondary");
        existing.ValidTo.Should().Be(new DateTime(2026, 6, 30));

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenIdIsInvalid()
    {
        // Arrange
        _idEncryption.TryDecrypt("bad").Returns(Guid.Empty);

        var command = new UpdateStaffAssignmentCommand(
            "bad",
            "stf_2",
            "site_12",
            "Secondary",
            new DateTime(2025, 9, 1),
            null
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenAssignmentDoesNotExist()
    {
        // Arrange
        var id = Guid.NewGuid();
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("nf");

        var command = new UpdateStaffAssignmentCommand(
            "enc-id",
            "stf_2",
            "site_12",
            "Secondary",
            new DateTime(2025, 9, 1),
            null
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenStaffMemberIdIsMalformed()
    {
        // Arrange -- the assignment itself is found, but the new StaffMemberId does not
        // decrypt to anything, so the reassignment must fail closed before saving.
        var id = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = _defaultTenantId,
            StaffMemberId = "stf_1",
            OrganizationUnitId = "site_9",
            AssignmentType = "Primary",
            ValidFrom = new DateTime(2025, 3, 1),
        };
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _idEncryption.TryDecrypt("not-a-real-token").Returns((Guid?)null);

        var command = new UpdateStaffAssignmentCommand(
            "enc-id",
            "not-a-real-token",
            "site_12",
            "Secondary",
            new DateTime(2025, 9, 1),
            null
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        existing
            .StaffMemberId.Should()
            .Be("stf_1", "a failed validation must not mutate the entity");
        await _staffReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenStaffMemberIsForeignTenantOrNonExistent()
    {
        // Arrange -- decrypts fine, but the reader can't resolve it in the caller's own
        // tenant (either it doesn't exist at all, or it belongs to a different tenant --
        // enumeration-safe: both produce the identical outcome).
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var foreignStaffId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            StaffMemberId = "stf_1",
            OrganizationUnitId = "site_9",
            AssignmentType = "Primary",
            ValidFrom = new DateTime(2025, 3, 1),
        };
        _currentUser.TenantId.Returns(tenantId);
        _staffRepository
            .GetByIdAsync(_staff1Id, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = _staff1Id, TenantId = tenantId });
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _idEncryption.TryDecrypt("stf_foreign").Returns(foreignStaffId);
        _staffReader
            .GetByIdAsync(tenantId, foreignStaffId, Arg.Any<CancellationToken>())
            .Returns(
                Error.NotFound(ErrorCodes.NotFound, "The referenced staff member was not found.")
            );
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new UpdateStaffAssignmentCommand(
            "enc-id",
            "stf_foreign",
            "site_12",
            "Secondary",
            new DateTime(2025, 9, 1),
            null
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existing
            .StaffMemberId.Should()
            .Be("stf_1", "a failed validation must not mutate the entity");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenOrganizationUnitIdIsMalformed()
    {
        // Arrange -- the assignment and the new StaffMemberId both resolve fine, but the
        // new OrganizationUnitId doesn't decrypt at all -- fails closed before saving.
        var id = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = _defaultTenantId,
            StaffMemberId = "stf_1",
            OrganizationUnitId = "site_9",
            AssignmentType = "Primary",
            ValidFrom = new DateTime(2025, 3, 1),
        };
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _idEncryption.TryDecrypt("not-a-real-token").Returns((Guid?)null);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);

        var command = new UpdateStaffAssignmentCommand(
            "enc-id",
            "stf_2",
            "not-a-real-token",
            "Secondary",
            new DateTime(2025, 9, 1),
            null
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        existing
            .OrganizationUnitId.Should()
            .Be("site_9", "a failed validation must not mutate the entity");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenOrganizationUnitIdMatchesNoOrganizationCoreType()
    {
        // Arrange -- decrypts fine, but no OrganizationCore-owned entity type (site, in this
        // test's fake registry) has a row with that id.
        var id = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var staffMemberId = Guid.NewGuid();
        var organizationUnitId = Guid.NewGuid();
        var existing = new Entity
        {
            Id = id,
            TenantId = tenantId,
            StaffMemberId = "stf_1",
            OrganizationUnitId = "site_9",
            AssignmentType = "Primary",
            ValidFrom = new DateTime(2025, 3, 1),
        };
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _staffRepository
            .GetByIdAsync(_staff1Id, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = _staff1Id, TenantId = tenantId });
        _staffRepository
            .GetByIdAsync(staffMemberId, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = staffMemberId, TenantId = tenantId });
        _idEncryption.TryDecrypt("enc-id").Returns(id);
        _repository.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(existing);
        _idEncryption.TryDecrypt("stf_2").Returns(staffMemberId);
        _idEncryption.TryDecrypt("nowhere").Returns(organizationUnitId);
        _staffReader
            .GetByIdAsync(tenantId, staffMemberId, Arg.Any<CancellationToken>())
            .Returns(
                new StaffSummary(staffMemberId, tenantId, "Test Staff", "test@example.com", true)
            );
        _entityExistence
            .ExistsAsync(
                "organization.site",
                organizationUnitId,
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new UpdateStaffAssignmentCommand(
            "enc-id",
            "stf_2",
            "nowhere",
            "Secondary",
            new DateTime(2025, 9, 1),
            null
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        existing
            .OrganizationUnitId.Should()
            .Be("site_9", "a failed validation must not mutate the entity");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
