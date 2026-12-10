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

public sealed class CreateStaffAssignmentCommandHandlerTests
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
    private readonly CreateStaffAssignmentCommandHandler _handler;

    public CreateStaffAssignmentCommandHandlerTests()
    {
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

        _handler = new CreateStaffAssignmentCommandHandler(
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
    public async Task Handle_ShouldReturnEncryptedId_WhenAssignmentIsCreatedSuccessfully()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var staffMemberId = Guid.NewGuid();
        var organizationUnitId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        // OrganizationUnitValidator.ExistsAsync is called with EffectiveTenantId, not
        // TenantId directly -- both must be stubbed or the existence check resolves
        // against a mismatched (null) tenant and this "happy path" test would 404.
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("stf_1").Returns(staffMemberId);
        _idEncryption.TryDecrypt("site_9").Returns(organizationUnitId);
        _staffReader
            .GetByIdAsync(tenantId, staffMemberId, Arg.Any<CancellationToken>())
            .Returns(
                new StaffSummary(staffMemberId, tenantId, "Test Staff", "test@example.com", true)
            );
        _staffRepository
            .GetByIdAsync(staffMemberId, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = staffMemberId, TenantId = tenantId });
        _entityExistence
            .ExistsAsync(
                "organization.site",
                organizationUnitId,
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var command = new CreateStaffAssignmentCommand(
            "stf_1",
            "site_9",
            "Primary",
            new DateTime(2025, 3, 1),
            null
        );
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-id");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("enc-id");

        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStampTenantId_FromCurrentUser()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var staffMemberId = Guid.NewGuid();
        var organizationUnitId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.ContextTenantId.Returns((Guid?)null);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-id");
        _idEncryption.TryDecrypt("stf_1").Returns(staffMemberId);
        _idEncryption.TryDecrypt("site_9").Returns(organizationUnitId);
        _staffReader
            .GetByIdAsync(tenantId, staffMemberId, Arg.Any<CancellationToken>())
            .Returns(
                new StaffSummary(staffMemberId, tenantId, "Test Staff", "test@example.com", true)
            );
        _staffRepository
            .GetByIdAsync(staffMemberId, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = staffMemberId, TenantId = tenantId });
        _entityExistence
            .ExistsAsync(
                "organization.site",
                organizationUnitId,
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var command = new CreateStaffAssignmentCommand(
            "stf_1",
            "site_9",
            "Primary",
            new DateTime(2025, 3, 1),
            null
        );

        // Act
        await _handler.Handle(command, CancellationToken.None);

        // Assert
        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
        captured.StaffMemberId.Should().Be("stf_1");
        captured.OrganizationUnitId.Should().Be("site_9");
        captured.AssignmentType.Should().Be("Primary");
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenStaffMemberIdIsMalformed()
    {
        // Arrange -- not a decryptable token at all (garbage/tampered input), so this must
        // fail closed before ever reaching the tenant-scoped reader check or the repository.
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _idEncryption.TryDecrypt("not-a-real-token").Returns((Guid?)null);
        var command = new CreateStaffAssignmentCommand(
            "not-a-real-token",
            "site_9",
            "Primary",
            new DateTime(2025, 3, 1),
            null
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _staffReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenStaffMemberIsForeignTenantOrNonExistent()
    {
        // Arrange -- decrypts fine, but the reader can't resolve it in the caller's own
        // tenant (either it doesn't exist at all, or it belongs to a different tenant --
        // enumeration-safe: both produce the identical outcome).
        var tenantId = Guid.NewGuid();
        var foreignStaffId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("stf_foreign").Returns(foreignStaffId);
        _staffReader
            .GetByIdAsync(tenantId, foreignStaffId, Arg.Any<CancellationToken>())
            .Returns(
                Error.NotFound(ErrorCodes.NotFound, "The referenced staff member was not found.")
            );
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new CreateStaffAssignmentCommand(
            "stf_foreign",
            "site_9",
            "Primary",
            new DateTime(2025, 3, 1),
            null
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnUnauthorized_WhenNoTenantContext()
    {
        // Arrange -- a platform Super Admin with no tenant context (no drill-down/impersonation
        // into a tenant) must be rejected outright, not silently create a NULL-TenantId row: the
        // global tenant query filter (BaseDbContext.ApplyTenantFilterForEntity) treats
        // TenantId == null as visible to every tenant, so a null-tenant StaffAssignment would
        // leak cross-tenant. _currentUser.TenantId is left unset here, so it defaults to null.
        var staffMemberId = Guid.NewGuid();
        _idEncryption.TryDecrypt("stf_1").Returns(staffMemberId);
        _idEncryption.TryDecrypt("site_9").Returns(Guid.NewGuid());
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-id");

        var command = new CreateStaffAssignmentCommand(
            "stf_1",
            "site_9",
            "Primary",
            new DateTime(2025, 3, 1),
            null
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _staffReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await _entityExistence
            .DidNotReceiveWithAnyArgs()
            .ExistsAsync(default!, default, default, default);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenOrganizationUnitIdIsMalformed()
    {
        // Arrange -- StaffMemberId decrypts fine, but OrganizationUnitId doesn't -- must
        // fail closed before ever reaching the existence check or the repository.
        var tenantId = Guid.NewGuid();
        var staffMemberId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("stf_1").Returns(staffMemberId);
        _idEncryption.TryDecrypt("not-a-real-token").Returns((Guid?)null);
        _staffReader
            .GetByIdAsync(tenantId, staffMemberId, Arg.Any<CancellationToken>())
            .Returns(
                new StaffSummary(staffMemberId, tenantId, "Test Staff", "test@example.com", true)
            );
        _staffRepository
            .GetByIdAsync(staffMemberId, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = staffMemberId, TenantId = tenantId });
        var command = new CreateStaffAssignmentCommand(
            "stf_1",
            "not-a-real-token",
            "Primary",
            new DateTime(2025, 3, 1),
            null
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenOrganizationUnitIdMatchesNoOrganizationCoreType()
    {
        // Arrange -- decrypts fine, but no OrganizationCore-owned entity type (site, in this
        // test's fake registry) has a row with that id.
        var tenantId = Guid.NewGuid();
        var staffMemberId = Guid.NewGuid();
        var organizationUnitId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.EffectiveTenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("stf_1").Returns(staffMemberId);
        _idEncryption.TryDecrypt("nowhere").Returns(organizationUnitId);
        _staffReader
            .GetByIdAsync(tenantId, staffMemberId, Arg.Any<CancellationToken>())
            .Returns(
                new StaffSummary(staffMemberId, tenantId, "Test Staff", "test@example.com", true)
            );
        _staffRepository
            .GetByIdAsync(staffMemberId, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = staffMemberId, TenantId = tenantId });
        _entityExistence
            .ExistsAsync(
                "organization.site",
                organizationUnitId,
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns(false);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var command = new CreateStaffAssignmentCommand(
            "stf_1",
            "nowhere",
            "Primary",
            new DateTime(2025, 3, 1),
            null
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }
}
