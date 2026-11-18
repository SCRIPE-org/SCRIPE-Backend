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

using Entity = PartyKernel.Domain.Entities.PartyPerson;

public sealed class CreatePartyPersonCommandHandlerTests
{
    private readonly IPartyPersonRepository _repository = Substitute.For<IPartyPersonRepository>();
    private readonly IPartyRepository _partyRepository = Substitute.For<IPartyRepository>();
    private readonly IPartyKernelUnitOfWork _unitOfWork = Substitute.For<IPartyKernelUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly CreatePartyPersonCommandHandler _handler;

    public CreatePartyPersonCommandHandlerTests()
    {
        // Default: an authenticated caller has a tenant context, so existing tests below that
        // don't stub TenantId explicitly still exercise the tenant-scoped path rather than the
        // null-tenant Unauthorized guard (Handle_ShouldReturnUnauthorized_WhenCurrentUserHasNoTenantContext
        // below overrides this back to null to test that guard specifically).
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        // Default: any queried party resolves as a valid, same-tenant, Type=Person party
        // (matching the PartyPerson/Person type invariant) so existing happy-path tests below
        // (which use inline Guid.NewGuid() ids) keep passing. PartyIdExistsAsync is left
        // unconfigured, which NSubstitute resolves to false (no conflict) by default.
        _partyRepository
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new Party
            {
                Id = callInfo.Arg<Guid>(),
                TenantId = _currentUser.TenantId,
                Type = PartyType.Person,
            });
        _handler = new CreatePartyPersonCommandHandler(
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
        var generatedId = Guid.NewGuid();
        await _repository.AddAsync(
            Arg.Do<Entity>(entity => entity.Id = generatedId),
            Arg.Any<CancellationToken>()
        );
        var command = new CreatePartyPersonCommand(
            Guid.NewGuid(),
            "Yusuf",
            "Karim",
            new DateTime(2010, 4, 3),
            true
        );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(generatedId);
        await _repository.Received(1).AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldStampCurrentTenant_OnCreatedEntity()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);

        var command = new CreatePartyPersonCommand(
            Guid.NewGuid(),
            "Mariam",
            "Saleh",
            new DateTime(1995, 11, 20),
            false
        );
        Entity? captured = null;
        await _repository.AddAsync(Arg.Do<Entity>(e => captured = e), Arg.Any<CancellationToken>());

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.TenantId.Should().Be(tenantId);
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenPartyDoesNotExist()
    {
        // Recovery: PartyId was previously assigned with zero existence/tenant check.
        var partyId = Guid.NewGuid();
        var command = new CreatePartyPersonCommand(
            partyId,
            "Yusuf",
            "Karim",
            new DateTime(2010, 4, 3),
            true
        );
        _partyRepository.GetByIdAsync(partyId, Arg.Any<CancellationToken>()).Returns((Party?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenPartyBelongsToAnotherTenant()
    {
        // A cross-tenant party is invisible to the tenant-scoped repository query, so it
        // surfaces identically to a nonexistent id: GetByIdAsync returns null.
        var partyId = Guid.NewGuid();
        var command = new CreatePartyPersonCommand(
            partyId,
            "Yusuf",
            "Karim",
            new DateTime(2010, 4, 3),
            true
        );
        _partyRepository.GetByIdAsync(partyId, Arg.Any<CancellationToken>()).Returns((Party?)null);
        _l.NotFound(Arg.Any<string>()).Returns("Not found");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenPartyTypeIsNotPerson()
    {
        // Gap: nothing previously stopped a Type=Organization party from acquiring a
        // PartyPerson row, even though PartyType models the two as mutually exclusive.
        var partyId = Guid.NewGuid();
        var tenantId = _currentUser.TenantId;
        var command = new CreatePartyPersonCommand(
            partyId,
            "Yusuf",
            "Karim",
            new DateTime(2010, 4, 3),
            true
        );
        _partyRepository
            .GetByIdAsync(partyId, Arg.Any<CancellationToken>())
            .Returns(
                new Party
                {
                    Id = partyId,
                    TenantId = tenantId,
                    Type = PartyType.Organization,
                }
            );

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenPartyAlreadyHasAPersonRecord()
    {
        // Gap: a second Create for the same PartyId previously reached SaveChanges and threw
        // an unhandled DbUpdateException against the DB's unique index on PartyId.
        var partyId = Guid.NewGuid();
        var tenantId = _currentUser.TenantId.GetValueOrDefault();
        var command = new CreatePartyPersonCommand(
            partyId,
            "Yusuf",
            "Karim",
            new DateTime(2010, 4, 3),
            true
        );
        _repository
            .PartyIdExistsAsync(partyId, tenantId, null, Arg.Any<CancellationToken>())
            .Returns(true);
        _l.AlreadyExists(Arg.Any<string>()).Returns("Already exists");

        var result = await _handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.AlreadyExists);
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
        var command = new CreatePartyPersonCommand(
            Guid.NewGuid(),
            "Yusuf",
            "Karim",
            new DateTime(2010, 4, 3),
            true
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
    public async Task Handle_ShouldReturnNotFound_WhenPartyHasNoTenantOwner()
    {
        var partyId = Guid.NewGuid();
        _partyRepository
            .GetByIdAsync(partyId, Arg.Any<CancellationToken>())
            .Returns(
                new Party
                {
                    Id = partyId,
                    TenantId = null,
                    Type = PartyType.Person,
                }
            );

        var result = await _handler.Handle(
            new CreatePartyPersonCommand(partyId, "Yusuf", "Karim", null, false),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRejectEmptyTenantContext()
    {
        _currentUser.TenantId.Returns(Guid.Empty);
        var result = await _handler.Handle(
            new CreatePartyPersonCommand(Guid.NewGuid(), "Yusuf", "Karim", null, false),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _partyRepository
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AddAsync(Arg.Any<Entity>(), Arg.Any<CancellationToken>());
    }
}
