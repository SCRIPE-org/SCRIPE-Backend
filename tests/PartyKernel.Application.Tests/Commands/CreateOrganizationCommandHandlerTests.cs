using Core.Application.Abstractions;
using Core.Application.Common;
using AwesomeAssertions;
using NSubstitute;
using PartyKernel.Application.Abstractions;
using PartyKernel.Application.Commands;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Tests.Commands;

public sealed class CreateOrganizationCommandHandlerTests
{
    private readonly IPartyRepository _parties = Substitute.For<IPartyRepository>();
    private readonly IPartyOrganizationRepository _organizations = Substitute.For<IPartyOrganizationRepository>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly CreateOrganizationCommandHandler _handler;

    public CreateOrganizationCommandHandlerTests()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _featureChecker.GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(-1);
        _handler = new CreateOrganizationCommandHandler(
            _parties, _organizations, _unitOfWork, _idEncryption, _currentUser, _featureChecker);
    }

    [Fact]
    public async Task Handle_ShouldStageMatchingPartyAndOrganization_AndCommitOnce()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-party-id");
        Party? party = null;
        PartyOrganization? profile = null;
        await _parties.AddAsync(Arg.Do<Party>(value => party = value), Arg.Any<CancellationToken>());
        await _organizations.AddAsync(Arg.Do<PartyOrganization>(value => profile = value), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(
            new CreateOrganizationCommand("الرياض الرياضي", "Riyadh Sports"),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-party-id");
        party.Should().NotBeNull();
        profile.Should().NotBeNull();
        party!.Id.Should().NotBe(Guid.Empty);
        party.TenantId.Should().Be(tenantId);
        party.Type.Should().Be(PartyType.Organization);
        party.DisplayName.Should().Be("Riyadh Sports");
        profile!.PartyId.Should().Be(party.Id);
        profile.TenantId.Should().Be(tenantId);
        profile.LegalName.Should().Be("الرياض الرياضي");
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldDefaultDisplayNameToLegalName()
    {
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-party-id");
        Party? party = null;
        await _parties.AddAsync(Arg.Do<Party>(value => party = value), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(
            new CreateOrganizationCommand("Al Ahly", null),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        party!.DisplayName.Should().Be("Al Ahly");
    }

    [Fact]
    public async Task Handle_ShouldRejectMissingTenant_BeforeQuotaOrWrites()
    {
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(
            new CreateOrganizationCommand("Al Ahly", null),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _featureChecker.DidNotReceive().GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _parties.DidNotReceive().AddAsync(Arg.Any<Party>(), Arg.Any<CancellationToken>());
        await _organizations.DidNotReceive().AddAsync(Arg.Any<PartyOrganization>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldEnforceZeroPartyQuota()
    {
        var tenantId = _currentUser.TenantId!.Value;
        _featureChecker.GetLimitAsync(tenantId, "PartyKernel.Parties.MaxPerTenant", Arg.Any<CancellationToken>()).Returns(0);
        _parties.CountAsync(Arg.Any<System.Linq.Expressions.Expression<Func<Party, bool>>>(), Arg.Any<CancellationToken>()).Returns(0);

        var result = await _handler.Handle(
            new CreateOrganizationCommand("Al Ahly", null),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _parties.DidNotReceive().AddAsync(Arg.Any<Party>(), Arg.Any<CancellationToken>());
        await _organizations.DidNotReceive().AddAsync(Arg.Any<PartyOrganization>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
