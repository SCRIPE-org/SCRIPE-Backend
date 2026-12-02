using System;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Marketplace.Application.Abstractions;
using Marketplace.Application.Commands;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Interfaces;
using NSubstitute;
using Xunit;

namespace Marketplace.Application.Tests;

public sealed class RegisterDeveloperProfileCommandHandlerTests
{
    private readonly IDeveloperProfileRepository _repo =
        Substitute.For<IDeveloperProfileRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IMarketplaceUnitOfWork _uow = Substitute.For<IMarketplaceUnitOfWork>();

    private RegisterDeveloperProfileCommandHandler CreateHandler()
    {
        return new RegisterDeveloperProfileCommandHandler(_repo, _currentUser, _uow);
    }

    [Fact]
    public async Task Handle_ShouldRegisterSuccessfully_WhenProfileDoesNotExist()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _repo
            .GetByTenantIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns((DeveloperProfile?)null);

        var handler = CreateHandler();
        // TenantId is intentionally NOT the caller's real tenant here -- the handler must
        // ignore it entirely and derive the real tenant from ICurrentUser (see the
        // "SpoofedTenantId" tests below for the security-relevant assertions).
        var command = new RegisterDeveloperProfileCommand(
            TenantId: tenantId,
            DeveloperName: "Test Dev",
            Website: "https://test.dev",
            SupportEmail: "support@test.dev",
            Bio: "Developer Bio"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeEmpty();

        await _repo
            .Received(1)
            .AddAsync(
                Arg.Is<DeveloperProfile>(p => p.TenantId == tenantId),
                Arg.Any<CancellationToken>()
            );
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenProfileAlreadyExists()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        var existingProfile = new DeveloperProfile { Id = Guid.NewGuid(), TenantId = tenantId };

        _repo.GetByTenantIdAsync(tenantId, Arg.Any<CancellationToken>()).Returns(existingProfile);

        var handler = CreateHandler();
        var command = new RegisterDeveloperProfileCommand(
            TenantId: tenantId,
            DeveloperName: "Test Dev",
            Website: "https://test.dev",
            SupportEmail: "support@test.dev",
            Bio: "Developer Bio"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Contain("Conflict");

        await _repo
            .DidNotReceive()
            .AddAsync(Arg.Any<DeveloperProfile>(), Arg.Any<CancellationToken>());
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_IgnoresSpoofedTenantId_AlwaysUsesCallersOwnTenant()
    {
        // Security regression test: a caller whose real (authenticated) tenant is
        // `callerTenantId` submits a request body claiming `TenantId = spoofedTenantId`
        // (another tenant entirely). The handler must derive the tenant from ICurrentUser
        // and completely ignore the request body value -- otherwise the caller could
        // register/impersonate a developer profile under another tenant's identity, and
        // could permanently block that victim tenant's own later real registration.
        var callerTenantId = Guid.NewGuid();
        var spoofedTenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(callerTenantId);
        _repo
            .GetByTenantIdAsync(callerTenantId, Arg.Any<CancellationToken>())
            .Returns((DeveloperProfile?)null);

        var handler = CreateHandler();
        var command = new RegisterDeveloperProfileCommand(
            TenantId: spoofedTenantId,
            DeveloperName: "Attacker Dev",
            Website: "https://attacker.dev",
            SupportEmail: "support@attacker.dev",
            Bio: "Bio"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        // Never even asked the repository about the spoofed tenant.
        await _repo
            .DidNotReceive()
            .GetByTenantIdAsync(spoofedTenantId, Arg.Any<CancellationToken>());
        await _repo
            .Received(1)
            .AddAsync(
                Arg.Is<DeveloperProfile>(p =>
                    p.TenantId == callerTenantId && p.TenantId != spoofedTenantId
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_NoTenantContext_ReturnsForbidden()
    {
        // A platform/system-level caller with no ambient tenant has no legitimate tenant to
        // register a developer profile under -- there is no "global" DeveloperProfile concept
        // (TenantId is a non-nullable Guid on the entity), so this must fail closed rather than
        // fall back to trusting whatever TenantId the request body happens to carry.
        _currentUser.TenantId.Returns((Guid?)null);

        var handler = CreateHandler();
        var command = new RegisterDeveloperProfileCommand(
            TenantId: Guid.NewGuid(),
            DeveloperName: "Test Dev",
            Website: "https://test.dev",
            SupportEmail: "support@test.dev",
            Bio: "Developer Bio"
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        await _repo
            .DidNotReceive()
            .AddAsync(Arg.Any<DeveloperProfile>(), Arg.Any<CancellationToken>());
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
