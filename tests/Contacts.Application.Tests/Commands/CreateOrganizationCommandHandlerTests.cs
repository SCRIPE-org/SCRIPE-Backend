using AstraFlow.Assertions;
using Contacts.Application.Abstractions;
using Contacts.Application.Commands;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;

namespace Contacts.Application.Tests.Commands;

public sealed class CreateOrganizationCommandHandlerTests
{
    private readonly IContactRepository _parties = Substitute.For<IContactRepository>();
    private readonly IOrganizationProfileRepository _organizations =
        Substitute.For<IOrganizationProfileRepository>();
    private readonly IOrganizationProfileCreateReceiptRepository _receipts =
        Substitute.For<IOrganizationProfileCreateReceiptRepository>();
    private readonly IContactTenantUsageStore _partyUsage =
        Substitute.For<IContactTenantUsageStore>();
    private readonly IContactsUnitOfWork _unitOfWork = Substitute.For<IContactsUnitOfWork>();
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

        Contact? party = null;
        OrganizationProfile? profile = null;
        await _parties.AddAsync(
            Arg.Do<Contact>(value => party = value),
            Arg.Any<CancellationToken>()
        );
        await _organizations.AddAsync(
            Arg.Do<OrganizationProfile>(value => profile = value),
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
        party.Type.Should().Be(ContactType.Organization);
        party.DisplayName.Should().Be("Riyadh Sports");
        profile!.ContactId.Should().Be(party.Id);
        profile.TenantId.Should().Be(tenantId);
        profile.LegalName.Should().Be("الرياض الرياضي");
        await _unitOfWork.Received(1).SaveContactCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldDefaultDisplayNameToLegalName()
    {
        Contact? party = null;
        await _parties.AddAsync(
            Arg.Do<Contact>(value => party = value),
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
        var contactId = Guid.NewGuid();
        var command = new CreateOrganizationCommand("Al Ahly LLC", "Al Ahly", "org-create-key");
        _receipts
            .FindAsync(tenantId, command.KeyHash!, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationProfileCreateReceipt
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    KeyHash = command.KeyHash!,
                    RequestHash = command.RequestHash,
                    ContactId = contactId,
                }
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(contactId);
        await _featureChecker
            .DidNotReceive()
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _parties.DidNotReceive().AddAsync(Arg.Any<Contact>(), Arg.Any<CancellationToken>());
        await _organizations
            .DidNotReceive()
            .AddAsync(Arg.Any<OrganizationProfile>(), Arg.Any<CancellationToken>());
        await _unitOfWork
            .DidNotReceive()
            .SaveContactCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RejectsSameIdempotencyKeyWithDifferentPayload()
    {
        var tenantId = _currentUser.TenantId!.Value;
        var command = new CreateOrganizationCommand("Changed Legal Name", null, "org-create-key");
        _receipts
            .FindAsync(tenantId, command.KeyHash!, Arg.Any<CancellationToken>())
            .Returns(
                new OrganizationProfileCreateReceipt
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    KeyHash = command.KeyHash!,
                    RequestHash = "different-payload-hash",
                    ContactId = Guid.NewGuid(),
                }
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
        result.Error.Type.Should().Be(ErrorType.Conflict);
        await _featureChecker
            .DidNotReceive()
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _unitOfWork
            .DidNotReceive()
            .SaveContactCreateChangesAsync(Arg.Any<CancellationToken>());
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
        await _parties.DidNotReceive().AddAsync(Arg.Any<Contact>(), Arg.Any<CancellationToken>());
        await _organizations
            .DidNotReceive()
            .AddAsync(Arg.Any<OrganizationProfile>(), Arg.Any<CancellationToken>());
        await _unitOfWork
            .DidNotReceive()
            .SaveContactCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldEnforceZeroPartyQuota()
    {
        var tenantId = _currentUser.TenantId!.Value;
        _featureChecker
            .GetLimitAsync(tenantId, "Contacts.Contacts.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(0);
        _partyUsage.TryReserveAsync(tenantId, 0, Arg.Any<CancellationToken>()).Returns(false);

        var result = await _handler.Handle(
            new CreateOrganizationCommand("Al Ahly", null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.QuotaExceeded);
        await _parties.DidNotReceive().AddAsync(Arg.Any<Contact>(), Arg.Any<CancellationToken>());
        await _organizations
            .DidNotReceive()
            .AddAsync(Arg.Any<OrganizationProfile>(), Arg.Any<CancellationToken>());
        await _unitOfWork
            .DidNotReceive()
            .SaveContactCreateChangesAsync(Arg.Any<CancellationToken>());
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
        await _parties.DidNotReceive().AddAsync(Arg.Any<Contact>(), Arg.Any<CancellationToken>());
        await _organizations
            .DidNotReceive()
            .AddAsync(Arg.Any<OrganizationProfile>(), Arg.Any<CancellationToken>());
        await _unitOfWork
            .DidNotReceive()
            .SaveContactCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectPartyCreationWhenTenantQuotaIsAlreadyReached()
    {
        var tenantId = _currentUser.TenantId!.Value;
        _featureChecker
            .GetLimitAsync(tenantId, "Contacts.Contacts.MaxPerTenant", Arg.Any<CancellationToken>())
            .Returns(5);
        _partyUsage.TryReserveAsync(tenantId, 5, Arg.Any<CancellationToken>()).Returns(false);

        var result = await _handler.Handle(
            new CreateOrganizationCommand("Al Ahly", null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.QuotaExceeded);
        await _parties.DidNotReceive().AddAsync(Arg.Any<Contact>(), Arg.Any<CancellationToken>());
        await _organizations
            .DidNotReceive()
            .AddAsync(Arg.Any<OrganizationProfile>(), Arg.Any<CancellationToken>());
        await _unitOfWork
            .DidNotReceive()
            .SaveContactCreateChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_MapsConcurrentQuotaLossToStableBusinessError()
    {
        _unitOfWork
            .SaveContactCreateChangesAsync(Arg.Any<CancellationToken>())
            .Returns(ContactCreateSaveOutcome.QuotaChangedConcurrently);

        var result = await _handler.Handle(
            new CreateOrganizationCommand("Al Ahly", null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.QuotaExceeded);
        result.Error.Type.Should().Be(Core.Application.Common.ErrorType.Validation);
    }
}
