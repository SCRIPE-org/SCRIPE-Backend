using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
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
    private readonly IPartyOrganizationRepository _organizations =
        Substitute.For<IPartyOrganizationRepository>();
    private readonly IPartyOrganizationCreateReceiptRepository _receipts =
        Substitute.For<IPartyOrganizationCreateReceiptRepository>();
    private readonly IPartyTenantUsageStore _partyUsage = Substitute.For<IPartyTenantUsageStore>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly CreateOrganizationCommandHandler _handler;

    public CreateOrganizationCommandHandlerTests()
    {
        _currentUser.TenantId.Returns(Guid.NewGuid());
        _featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);
        _partyUsage
            .TryReserveAsync(Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _handler = new CreateOrganizationCommandHandler(
            _parties,
            _organizations,
            _receipts,
            _partyUsage,
            _unitOfWork,
            _currentUser,
            _featureChecker
        );
    }

    [Fact]
    public async Task Handle_ShouldStageMatchingPartyAndOrganization_AndCommitOnce()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        Party? party = null;
        PartyOrganization? profile = null;
        await _parties.AddAsync(
            Arg.Do<Party>(value => party = value),
            Arg.Any<CancellationToken>()
        );
        await _organizations.AddAsync(
            Arg.Do<PartyOrganization>(value => profile = value),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(
            new CreateOrganizationCommand("الرياض الرياضي", "Riyadh Sports"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBe(Guid.Empty);
        party.Should().NotBeNull();
        profile.Should().NotBeNull();
        party!.Id.Should().NotBe(Guid.Empty);
        party.TenantId.Should().Be(tenantId);
        party.Type.Should().Be(PartyType.Organization);
        party.DisplayName.Should().Be("Riyadh Sports");
        profile!.PartyId.Should().Be(party.Id);
        profile.TenantId.Should().Be(tenantId);
        profile.LegalName.Should().Be("الرياض الرياضي");
        await _unitOfWork.Received(1).SavePartyCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldDefaultDisplayNameToLegalName()
    {
        Party? party = null;
        await _parties.AddAsync(
            Arg.Do<Party>(value => party = value),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(
            new CreateOrganizationCommand("Al Ahly", null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        party!.DisplayName.Should().Be("Al Ahly");
    }

    [Fact]
    public async Task Handle_ReplaysSameIdempotencyKeyAndPayloadWithoutCreatingAnotherParty()
    {
        var tenantId = _currentUser.TenantId!.Value;
        var partyId = Guid.NewGuid();
        var command = new CreateOrganizationCommand("Al Ahly LLC", "Al Ahly", "org-create-key");
        _receipts
            .FindAsync(tenantId, command.KeyHash!, Arg.Any<CancellationToken>())
            .Returns(
                new PartyOrganizationCreateReceipt
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    KeyHash = command.KeyHash!,
                    RequestHash = command.RequestHash,
                    PartyId = partyId,
                }
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(partyId);
        await _featureChecker
            .DidNotReceive()
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _parties.DidNotReceive().AddAsync(Arg.Any<Party>(), Arg.Any<CancellationToken>());
        await _organizations
            .DidNotReceive()
            .AddAsync(Arg.Any<PartyOrganization>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SavePartyCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RejectsSameIdempotencyKeyWithDifferentPayload()
    {
        var tenantId = _currentUser.TenantId!.Value;
        var command = new CreateOrganizationCommand("Changed Legal Name", null, "org-create-key");
        _receipts
            .FindAsync(tenantId, command.KeyHash!, Arg.Any<CancellationToken>())
            .Returns(
                new PartyOrganizationCreateReceipt
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    KeyHash = command.KeyHash!,
                    RequestHash = "different-payload-hash",
                    PartyId = Guid.NewGuid(),
                }
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        result.Error.Type.Should().Be(ErrorType.Conflict);
        await _featureChecker
            .DidNotReceive()
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SavePartyCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectMissingTenant_BeforeQuotaOrWrites()
    {
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(
            new CreateOrganizationCommand("Al Ahly", null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _featureChecker
            .DidNotReceive()
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _parties.DidNotReceive().AddAsync(Arg.Any<Party>(), Arg.Any<CancellationToken>());
        await _organizations
            .DidNotReceive()
            .AddAsync(Arg.Any<PartyOrganization>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SavePartyCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldEnforceZeroPartyQuota()
    {
        var tenantId = _currentUser.TenantId!.Value;
        _featureChecker
            .GetLimitAsync(
                tenantId,
                "PartyKernel.Parties.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(0);
        _partyUsage.TryReserveAsync(tenantId, 0, Arg.Any<CancellationToken>()).Returns(false);

        var result = await _handler.Handle(
            new CreateOrganizationCommand("Al Ahly", null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.QuotaExceeded);
        await _parties.DidNotReceive().AddAsync(Arg.Any<Party>(), Arg.Any<CancellationToken>());
        await _organizations
            .DidNotReceive()
            .AddAsync(Arg.Any<PartyOrganization>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SavePartyCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectEmptyTenant_BeforeQuotaOrWrites()
    {
        _currentUser.TenantId.Returns(Guid.Empty);

        var result = await _handler.Handle(
            new CreateOrganizationCommand("Al Ahly", null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _featureChecker
            .DidNotReceive()
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _parties.DidNotReceive().AddAsync(Arg.Any<Party>(), Arg.Any<CancellationToken>());
        await _organizations
            .DidNotReceive()
            .AddAsync(Arg.Any<PartyOrganization>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SavePartyCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectPartyCreationWhenTenantQuotaIsAlreadyReached()
    {
        var tenantId = _currentUser.TenantId!.Value;
        _featureChecker
            .GetLimitAsync(
                tenantId,
                "PartyKernel.Parties.MaxPerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(5);
        _partyUsage.TryReserveAsync(tenantId, 5, Arg.Any<CancellationToken>()).Returns(false);

        var result = await _handler.Handle(
            new CreateOrganizationCommand("Al Ahly", null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.QuotaExceeded);
        await _parties.DidNotReceive().AddAsync(Arg.Any<Party>(), Arg.Any<CancellationToken>());
        await _organizations
            .DidNotReceive()
            .AddAsync(Arg.Any<PartyOrganization>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SavePartyCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_MapsConcurrentQuotaLossToStableBusinessError()
    {
        _unitOfWork
            .SavePartyCreateChangesAsync(Arg.Any<CancellationToken>())
            .Returns(PartyCreateSaveOutcome.QuotaChangedConcurrently);

        var result = await _handler.Handle(
            new CreateOrganizationCommand("Al Ahly", null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.QuotaExceeded);
        result.Error.Type.Should().Be(Core.Application.Common.ErrorType.Validation);
    }
}
