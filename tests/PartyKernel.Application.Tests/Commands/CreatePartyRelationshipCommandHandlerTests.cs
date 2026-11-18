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

using Entity = PartyKernel.Domain.Entities.PartyRelationship;

public sealed class CreatePartyRelationshipCommandHandlerTests
{
    private readonly IPartyRelationshipRepository _repository =
        Substitute.For<IPartyRelationshipRepository>();
    private readonly IPartyRepository _partyRepository = Substitute.For<IPartyRepository>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly CreatePartyRelationshipCommandHandler _handler;

    public CreatePartyRelationshipCommandHandlerTests()
    {
        // Default: an authenticated caller has a tenant context, so existing tests below that
        // don't stub TenantId explicitly still exercise the tenant-scoped path rather than the
        // null-tenant Unauthorized guard (Handle_ShouldReturnUnauthorized_WhenCurrentUserHasNoTenantContext
        // below overrides this back to null to test that guard specifically).
        _currentUser.TenantId.Returns(Guid.NewGuid());
        // Default: any queried party resolves as a valid, same-tenant party so existing
        // happy-path tests below (which use inline Guid.NewGuid() ids) keep passing.
        _partyRepository
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new Party
            {
                Id = callInfo.Arg<Guid>(),
                TenantId = _currentUser.TenantId,
            });
        _handler = new CreatePartyRelationshipCommandHandler(
            _repository,
            _partyRepository,
            _unitOfWork,
            _l,
            _currentUser
        );
    }

    [Fact]
    public async Task Handle_ShouldReturnInternalId_WhenEntityIsCreatedSuccessfully()
    {
        Entity? captured = null;
        await _repository.AddAsync(
            Arg.Do<Entity>(entity => captured = entity),
            Arg.Any<CancellationToken>()
        );
        var command = new CreatePartyRelationshipCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            PartyRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeEmpty();
        result.Value.Should().Be(captured!.Id);
        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStampCurrentTenant_OnCreatedEntity()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        var command = new CreatePartyRelationshipCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            PartyRelationshipType.EmergencyContact,
            DateTime.UtcNow,
            DateTime.UtcNow.AddYears(1)
        );
        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenSourcePartyDoesNotExist()
    {
        // Recovery: SourcePartyId/TargetPartyId were previously assigned with
        // zero existence/tenant check.
        var sourcePartyId = Guid.NewGuid();
        var targetPartyId = Guid.NewGuid();
        var command = new CreatePartyRelationshipCommand(
            sourcePartyId,
            targetPartyId,
            PartyRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );
        _partyRepository
            .GetByIdAsync(sourcePartyId, Arg.Any<CancellationToken>())
            .Returns((Party?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenSourcePartyBelongsToAnotherTenant()
    {
        // A cross-tenant source party is invisible to the tenant-scoped repository query, so
        // it surfaces identically to a nonexistent id: GetByIdAsync returns null. Target side
        // resolves via the constructor default (valid), proving source-side rejection is
        // independent of the target side.
        var sourcePartyId = Guid.NewGuid();
        var targetPartyId = Guid.NewGuid();
        var command = new CreatePartyRelationshipCommand(
            sourcePartyId,
            targetPartyId,
            PartyRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );
        _partyRepository
            .GetByIdAsync(sourcePartyId, Arg.Any<CancellationToken>())
            .Returns((Party?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenTargetPartyDoesNotExist()
    {
        // Source side resolves via the constructor default (valid), proving the rejection is
        // caused specifically by the target party check, independent of the source side.
        var sourcePartyId = Guid.NewGuid();
        var targetPartyId = Guid.NewGuid();
        var command = new CreatePartyRelationshipCommand(
            sourcePartyId,
            targetPartyId,
            PartyRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );
        _partyRepository
            .GetByIdAsync(targetPartyId, Arg.Any<CancellationToken>())
            .Returns((Party?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenTargetPartyBelongsToAnotherTenant()
    {
        // A cross-tenant target party is invisible to the tenant-scoped repository query, so
        // it surfaces identically to a nonexistent id: GetByIdAsync returns null.
        var sourcePartyId = Guid.NewGuid();
        var targetPartyId = Guid.NewGuid();
        var command = new CreatePartyRelationshipCommand(
            sourcePartyId,
            targetPartyId,
            PartyRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );
        _partyRepository
            .GetByIdAsync(targetPartyId, Arg.Any<CancellationToken>())
            .Returns((Party?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenSourceAndTargetAreTheSameParty()
    {
        // Gap: nothing previously stopped a party from being recorded in a relationship with
        // itself.
        var partyId = Guid.NewGuid();
        var command = new CreatePartyRelationshipCommand(
            partyId,
            partyId,
            PartyRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _partyRepository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnUnauthorized_WhenCurrentUserHasNoTenantContext()
    {
        // P0 fix: a null TenantId (e.g. a platform Super Admin with no tenant context) must
        // never reach entity construction — BaseDbContext's global tenant query filter treats a
        // NULL TenantId row as visible to every tenant, turning a missing guard into a live
        // cross-tenant leak.
        _currentUser.TenantId.Returns((Guid?)null);
        var command = new CreatePartyRelationshipCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            PartyRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _partyRepository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnUnauthorized_WhenCurrentUserTenantIsEmpty()
    {
        _currentUser.TenantId.Returns(Guid.Empty);
        var command = new CreatePartyRelationshipCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            PartyRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _partyRepository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenGuardianRelationshipHasOrganizationSource()
    {
        var tenantId = _currentUser.TenantId;
        var sourcePartyId = Guid.NewGuid();
        var targetPartyId = Guid.NewGuid();
        var sourceParty = new Party
        {
            Id = sourcePartyId,
            TenantId = tenantId,
            Type = PartyType.Organization,
        };
        var targetParty = new Party
        {
            Id = targetPartyId,
            TenantId = tenantId,
            Type = PartyType.Person,
        };
        _partyRepository
            .GetByIdAsync(sourcePartyId, Arg.Any<CancellationToken>())
            .Returns(sourceParty);
        _partyRepository
            .GetByIdAsync(targetPartyId, Arg.Any<CancellationToken>())
            .Returns(targetParty);

        var command = new CreatePartyRelationshipCommand(
            sourcePartyId,
            targetPartyId,
            PartyRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        result.Error.Message.Should().Contain("requires both parties to be of type Person");
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenGuardianRelationshipHasOrganizationTarget()
    {
        var tenantId = _currentUser.TenantId;
        var sourcePartyId = Guid.NewGuid();
        var targetPartyId = Guid.NewGuid();
        var sourceParty = new Party
        {
            Id = sourcePartyId,
            TenantId = tenantId,
            Type = PartyType.Person,
        };
        var targetParty = new Party
        {
            Id = targetPartyId,
            TenantId = tenantId,
            Type = PartyType.Organization,
        };
        _partyRepository
            .GetByIdAsync(sourcePartyId, Arg.Any<CancellationToken>())
            .Returns(sourceParty);
        _partyRepository
            .GetByIdAsync(targetPartyId, Arg.Any<CancellationToken>())
            .Returns(targetParty);

        var command = new CreatePartyRelationshipCommand(
            sourcePartyId,
            targetPartyId,
            PartyRelationshipType.Guardian,
            DateTime.UtcNow,
            null
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        result.Error.Message.Should().Contain("requires both parties to be of type Person");
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
