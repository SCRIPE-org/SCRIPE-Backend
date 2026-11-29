using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mapper;
using AwesomeAssertions;
using NSubstitute;
using OrganizationCore.Application.Queries;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Tests.Queries;

using Entity = OrganizationCore.Domain.Entities.Department;

public sealed class GetDepartmentByIdQueryHandlerTests
{
    private readonly IDepartmentRepository _repository = Substitute.For<IDepartmentRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IMapper _mapper = Substitute.For<IMapper>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly GetDepartmentByIdQueryHandler _handler;
    private readonly Guid _ownTenantId = Guid.NewGuid();

    public GetDepartmentByIdQueryHandlerTests()
    {
        _currentUser.TenantId.Returns(_ownTenantId);
        _handler = new GetDepartmentByIdQueryHandler(_repository, _idEncryption, _mapper, _l, _currentUser);
    }

    [Fact]
    public async Task Handle_ShouldReturnResponse_WhenEntityExists()
    {
        // Arrange
        var query = new GetDepartmentByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid, TenantId = _ownTenantId };
        var expectedResponse = new DepartmentResponse(
            query.Id,
            "Test Department",
            "encrypted-branch-id",
            null,
            DateTime.UtcNow,
            null);

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository.GetDetailedByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existingEntity);
        _mapper.Map<DepartmentResponse>(existingEntity).Returns(expectedResponse);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(expectedResponse);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenIdIsInvalid()
    {
        // Arrange
        var query = new GetDepartmentByIdQuery("invalid-id");
        _idEncryption.TryDecrypt(query.Id).Returns(Guid.Empty);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenEntityDoesNotExist()
    {
        // Arrange
        var query = new GetDepartmentByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository.GetDetailedByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns((Entity?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_ShouldReturnForbidden_WhenEntityBelongsToAnotherTenantOrHasNullTenant(bool isNullTenant)
    {
        var query = new GetDepartmentByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity
        {
            Id = decryptedGuid,
            TenantId = isNullTenant ? null : Guid.NewGuid()
        };

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository.GetDetailedByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existingEntity);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }

    [Fact]
    public async Task Handle_ShouldReturnForbidden_WhenCallerHasNoTenantAndIsNotSuperAdmin()
    {
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.IsSuperAdmin.Returns(false);

        var query = new GetDepartmentByIdQuery("encrypted-id");
        var decryptedGuid = Guid.NewGuid();
        var existingEntity = new Entity { Id = decryptedGuid, TenantId = _ownTenantId };

        _idEncryption.TryDecrypt(query.Id).Returns(decryptedGuid);
        _repository.GetDetailedByIdAsync(decryptedGuid, Arg.Any<CancellationToken>()).Returns(existingEntity);

        var result = await _handler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.TenantAccessDenied);
    }
}
