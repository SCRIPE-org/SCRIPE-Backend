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

using Entity = Hrms.Domain.Entities.EmploymentRecord;

public sealed class CreateEmploymentRecordCommandHandlerTests
{
    private readonly IEmploymentRecordRepository _repository =
        Substitute.For<IEmploymentRecordRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly IStaffReader _staffReader = Substitute.For<IStaffReader>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IStaffMemberRepository _staffRepository =
        Substitute.For<IStaffMemberRepository>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly CreateEmploymentRecordCommandHandler _handler;

    public CreateEmploymentRecordCommandHandlerTests()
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
        _handler = new CreateEmploymentRecordCommandHandler(
            _repository,
            _idEncryption,
            _unitOfWork,
            _staffReader,
            _l,
            _currentUser,
            _staffRepository,
            _scopeResolver
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenEntityIsCreatedSuccessfully()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var staffMemberId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.TryDecrypt("stf_1").Returns(staffMemberId);
        _staffReader
            .GetByIdAsync(tenantId, staffMemberId, Arg.Any<CancellationToken>())
            .Returns(
                new StaffSummary(staffMemberId, tenantId, "Test Staff", "test@example.com", true)
            );
        _staffRepository
            .GetByIdAsync(staffMemberId, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = staffMemberId, TenantId = tenantId });
        var command = new CreateEmploymentRecordCommand(
            "stf_1",
            "FullTime",
            new DateTime(2024, 1, 15),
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
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-id");
        _idEncryption.TryDecrypt("stf_1").Returns(staffMemberId);
        _staffReader
            .GetByIdAsync(tenantId, staffMemberId, Arg.Any<CancellationToken>())
            .Returns(
                new StaffSummary(staffMemberId, tenantId, "Test Staff", "test@example.com", true)
            );
        _staffRepository
            .GetByIdAsync(staffMemberId, Arg.Any<CancellationToken>())
            .Returns(new StaffMember { Id = staffMemberId, TenantId = tenantId });

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var command = new CreateEmploymentRecordCommand(
            "stf_1",
            "FullTime",
            new DateTime(2024, 1, 15),
            null
        );

        // Act
        await _handler.Handle(command, CancellationToken.None);

        // Assert
        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
    }

    [Fact]
    public async Task Handle_ShouldReturnInvalidId_WhenStaffMemberIdIsMalformed()
    {
        // Arrange -- not a decryptable token at all (garbage/tampered input), so this must
        // fail closed before ever reaching the tenant-scoped reader check or the repository.
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _idEncryption.TryDecrypt("not-a-real-token").Returns((Guid?)null);
        var command = new CreateEmploymentRecordCommand(
            "not-a-real-token",
            "FullTime",
            new DateTime(2024, 1, 15),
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

        var command = new CreateEmploymentRecordCommand(
            "stf_foreign",
            "FullTime",
            new DateTime(2024, 1, 15),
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
        // TenantId == null as visible to every tenant, so a null-tenant EmploymentRecord would
        // leak cross-tenant. _currentUser.TenantId is left unset here, so it defaults to null.
        var staffMemberId = Guid.NewGuid();
        _idEncryption.TryDecrypt("stf_1").Returns(staffMemberId);

        var command = new CreateEmploymentRecordCommand(
            "stf_1",
            "FullTime",
            new DateTime(2024, 1, 15),
            null
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _staffReader.DidNotReceiveWithAnyArgs().GetByIdAsync(default, default, default);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
