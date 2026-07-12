using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using FluentAssertions;
using NSubstitute;
using Hrms.Application.Commands;
using Hrms.Application.Abstractions;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Tests.Commands;

using Entity = Hrms.Domain.Entities.StaffCompetency;

public sealed class CreateStaffCompetencyCommandHandlerTests
{
    private readonly IStaffCompetencyRepository _repository = Substitute.For<IStaffCompetencyRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IHrmsUnitOfWork _unitOfWork = Substitute.For<IHrmsUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly CreateStaffCompetencyCommandHandler _handler;

    public CreateStaffCompetencyCommandHandlerTests()
    {
        _handler = new CreateStaffCompetencyCommandHandler(_repository, _idEncryption, _unitOfWork, _l, _currentUser);
    }

    [Fact]
    public async Task Handle_ShouldReturnEncryptedId_WhenEntityIsCreatedSuccessfully()
    {
        // Arrange
        var command = new CreateStaffCompetencyCommand("stf_1", "Goalkeeper Coaching", "Advanced");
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
        _currentUser.TenantId.Returns(tenantId);

        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var command = new CreateStaffCompetencyCommand("stf_1", "Goalkeeper Coaching", "Advanced");
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-id");

        // Act
        await _handler.Handle(command, CancellationToken.None);

        // Assert
        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
        captured.StaffMemberId.Should().Be("stf_1");
        captured.CompetencyName.Should().Be("Goalkeeper Coaching");
        captured.Level.Should().Be("Advanced");
    }
}
