using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using NSubstitute;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Commands;
using Venue.Application.Queries;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Xunit;

namespace Venue.Application.Tests.Authorization;

/// <summary>
/// Proves enterprise operational scope enforcement in Venue workflows:
/// 1. Collection filtering (Authorized resources A & B included, Unauthorized C excluded)
/// 2. Direct read denial (A & B succeed, C fails with indistinguishable NotFound)
/// 3. Direct write denial (A succeeds and persists, C fails with NotFound without mutation)
/// 4. Direct delete denial (A succeeds, C fails with NotFound without deletion)
/// 5. ID tampering prevention (tampered ciphertext fails fast with InvalidId)
/// 6. Access revocation (revoking scope grant immediately cuts off access to Resource B)
/// </summary>
public sealed class VenueOperationalScopeEnforcementTests
{
    private const string EncResA = "enc-res-a";
    private const string EncResB = "enc-res-b";
    private const string EncResC = "enc-res-c";
    private const string TamperedEncId = "tampered-bad-cipher";

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _resAId = Guid.NewGuid();
    private readonly Guid _resBId = Guid.NewGuid();
    private readonly Guid _resCId = Guid.NewGuid();
    private readonly Guid _site1Id = Guid.NewGuid();
    private readonly Guid _facility1Id = Guid.NewGuid();
    private readonly Guid _site2Id = Guid.NewGuid();
    private readonly Guid _facility2Id = Guid.NewGuid();
    private readonly Guid _profileAId = Guid.NewGuid();
    private readonly Guid _profileBId = Guid.NewGuid();
    private readonly Guid _profileCId = Guid.NewGuid();

    private readonly ISchedulableResourceRepository _repo =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly SecureIdMapper _secureIds;
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFacilityResourceProfileReader _profileReader =
        Substitute.For<IFacilityResourceProfileReader>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();

    private readonly VenueOperationalScopeGuard _guard;
    private readonly GetSchedulableResourceByIdQueryHandler _readHandler;
    private readonly UpdateSchedulableResourceCommandHandler _updateHandler;
    private readonly DeleteSchedulableResourceCommandHandler _deleteHandler;
    private readonly GetSchedulableResourcesQueryHandler _listHandler;
    private readonly SchedulableResource _resA;
    private readonly SchedulableResource _resB;
    private readonly SchedulableResource _resC;

    /// <summary>
    /// Initializes a new instance of the <see cref="VenueOperationalScopeEnforcementTests"/> class.
    /// </summary>
    public VenueOperationalScopeEnforcementTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.TenantId.Returns(_tenantId);
        _l[Arg.Any<string>()].Returns("message");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("message");
        _l.NotFound(Arg.Any<string>()).Returns("Not found");
        _l.Entity(Arg.Any<string>()).Returns("Resource");

        _idEncryption.TryDecrypt(EncResA).Returns(_resAId);
        _idEncryption.TryDecrypt(EncResB).Returns(_resBId);
        _idEncryption.TryDecrypt(EncResC).Returns(_resCId);
        _idEncryption.TryDecrypt(TamperedEncId).Returns((Guid?)null);
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        _idEncryption.Encrypt(_resAId).Returns(EncResA);
        _idEncryption.Encrypt(_resBId).Returns(EncResB);
        _idEncryption.Encrypt(_resCId).Returns(EncResC);
        _secureIds = new SecureIdMapper(new ScripeSecureIdCodec(_idEncryption));

        _resA = Resource(_resAId, "Resource A", _profileAId);
        _resB = Resource(_resBId, "Resource B", _profileBId);
        _resC = Resource(_resCId, "Resource C (Unauthorized)", _profileCId);
        _repo.GetByIdAsync(_resAId, Arg.Any<CancellationToken>()).Returns(_resA);
        _repo.GetByIdAsync(_resBId, Arg.Any<CancellationToken>()).Returns(_resB);
        _repo.GetByIdAsync(_resCId, Arg.Any<CancellationToken>()).Returns(_resC);

        _profileReader
            .GetByIdAsync(_tenantId, _profileAId, Arg.Any<CancellationToken>())
            .Returns(
                Result<FacilityResourceProfileSummary>.Success(
                    Profile(_profileAId, "Profile A", _facility1Id, _site1Id)
                )
            );
        _profileReader
            .GetByIdAsync(_tenantId, _profileBId, Arg.Any<CancellationToken>())
            .Returns(
                Result<FacilityResourceProfileSummary>.Success(
                    Profile(_profileBId, "Profile B", _facility1Id, _site1Id)
                )
            );
        _profileReader
            .GetByIdAsync(_tenantId, _profileCId, Arg.Any<CancellationToken>())
            .Returns(
                Result<FacilityResourceProfileSummary>.Success(
                    Profile(_profileCId, "Profile C", _facility2Id, _site2Id)
                )
            );

        StubScope(_site1Id, _facility1Id, true);
        StubScope(_site2Id, _facility2Id, false);

        _guard = new VenueOperationalScopeGuard(_currentUser, _profileReader, _scopeResolver, _l);
        _readHandler = new GetSchedulableResourceByIdQueryHandler(
            _repo,
            _idEncryption,
            _secureIds,
            _l,
            _guard
        );
        _updateHandler = new UpdateSchedulableResourceCommandHandler(
            _repo,
            _idEncryption,
            _unitOfWork,
            _l,
            _guard
        );
        _deleteHandler = new DeleteSchedulableResourceCommandHandler(
            _repo,
            _idEncryption,
            _unitOfWork,
            _l,
            _guard
        );
        _listHandler = new GetSchedulableResourcesQueryHandler(
            _repo,
            _idEncryption,
            _secureIds,
            _l,
            _scopeResolver,
            _currentUser
        );
    }

    /// <summary>Verifies collection filtering includes authorized resources and excludes unauthorized ones.</summary>
    [Fact]
    public async Task CollectionFiltering_IncludesAuthorizedResourcesAAndB_ExcludesUnauthorizedResourceC()
    {
        IReadOnlyList<(Guid SiteId, Guid FacilityId, Guid ResourceId)> allTargets =
        [
            (_site1Id, _facility1Id, _resAId),
            (_site1Id, _facility1Id, _resBId),
            (_site2Id, _facility2Id, _resCId),
        ];
        _repo.GetAllTargetsAsync(_tenantId, Arg.Any<CancellationToken>()).Returns(allTargets);
        _scopeResolver
            .GetAccessibleResourceIdsAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<OperationalScopeTarget>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns((IReadOnlyCollection<Guid>)[_resAId, _resBId]);
        _repo
            .GetPagedAsync(
                1,
                100,
                null,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Is<IReadOnlyCollection<Guid>?>(ids =>
                    ids != null
                    && ids.Contains(_resAId)
                    && ids.Contains(_resBId)
                    && !ids.Contains(_resCId)
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<SchedulableResource>)[_resA, _resB], 2));

        var result = await _listHandler.Handle(
            new GetSchedulableResourcesQuery(1, 100),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Items.Select(x => x.Id).Should().Equal(EncResA, EncResB);
        await _repo
            .Received(1)
            .GetPagedAsync(
                1,
                100,
                null,
                Arg.Any<IReadOnlyCollection<Guid>?>(),
                Arg.Is<IReadOnlyCollection<Guid>?>(ids =>
                    ids != null
                    && ids.Contains(_resAId)
                    && ids.Contains(_resBId)
                    && !ids.Contains(_resCId)
                ),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>Verifies direct reads succeed for authorized resources and return NotFound when unauthorized.</summary>
    [Fact]
    public async Task DirectRead_AllowsAuthorizedResourcesAAndB_DeniesUnauthorizedResourceCWithIndistinguishableNotFound()
    {
        var resultA = await _readHandler.Handle(
            new GetSchedulableResourceByIdQuery(EncResA),
            CancellationToken.None
        );
        resultA.IsSuccess.Should().BeTrue();
        resultA.Value.Id.Should().Be(EncResA);
        resultA.Value.Name.Should().Be("Resource A");

        var resultB = await _readHandler.Handle(
            new GetSchedulableResourceByIdQuery(EncResB),
            CancellationToken.None
        );
        resultB.IsSuccess.Should().BeTrue();
        resultB.Value.Id.Should().Be(EncResB);
        resultB.Value.Name.Should().Be("Resource B");

        var resultC = await _readHandler.Handle(
            new GetSchedulableResourceByIdQuery(EncResC),
            CancellationToken.None
        );
        resultC.IsSuccess.Should().BeFalse();
        resultC.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    /// <summary>Verifies direct writes succeed for authorized resources and fail with NotFound for unauthorized ones.</summary>
    [Fact]
    public async Task DirectWrite_AllowsAuthorizedResourceA_DeniesUnauthorizedResourceCWithoutMutation()
    {
        var resultA = await _updateHandler.Handle(
            UpdateCmd(EncResA, "Updated A", "Desc"),
            CancellationToken.None
        );
        resultA.IsSuccess.Should().BeTrue();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        _unitOfWork.ClearReceivedCalls();

        var resultC = await _updateHandler.Handle(
            UpdateCmd(EncResC, "Updated C (Attacked)", "Desc"),
            CancellationToken.None
        );
        resultC.IsSuccess.Should().BeFalse();
        resultC.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>Verifies direct deletes succeed for authorized resources and fail with NotFound for unauthorized ones.</summary>
    [Fact]
    public async Task DirectDelete_AllowsAuthorizedResourceA_DeniesUnauthorizedResourceCWithoutDeletion()
    {
        var resultA = await _deleteHandler.Handle(
            new DeleteSchedulableResourceCommand(EncResA),
            CancellationToken.None
        );
        resultA.IsSuccess.Should().BeTrue();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        _unitOfWork.ClearReceivedCalls();

        var resultC = await _deleteHandler.Handle(
            new DeleteSchedulableResourceCommand(EncResC),
            CancellationToken.None
        );
        resultC.IsSuccess.Should().BeFalse();
        resultC.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>Verifies tampered identifiers fail immediately with InvalidId before repository or scope lookup.</summary>
    [Fact]
    public async Task IdTampering_FailsImmediatelyWithInvalidId_BeforeRepositoryOrScopeResolution()
    {
        var readTampered = await _readHandler.Handle(
            new GetSchedulableResourceByIdQuery(TamperedEncId),
            CancellationToken.None
        );
        readTampered.IsSuccess.Should().BeFalse();
        readTampered.Error.Code.Should().Be(ErrorCodes.InvalidId);

        var updateTampered = await _updateHandler.Handle(
            UpdateCmd(TamperedEncId, "Hacked"),
            CancellationToken.None
        );
        updateTampered.IsSuccess.Should().BeFalse();
        updateTampered.Error.Code.Should().Be(ErrorCodes.InvalidId);

        await _repo.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>Verifies revoking a scope grant immediately denies subsequent reads and writes.</summary>
    [Fact]
    public async Task AccessRevocation_WhenGrantRevoked_ImmediatelyCutsOffAccessToResourceB()
    {
        var initialRead = await _readHandler.Handle(
            new GetSchedulableResourceByIdQuery(EncResB),
            CancellationToken.None
        );
        initialRead.IsSuccess.Should().BeTrue();
        initialRead.Value.Id.Should().Be(EncResB);

        StubScope(_site1Id, _facility1Id, false);

        var revokedRead = await _readHandler.Handle(
            new GetSchedulableResourceByIdQuery(EncResB),
            CancellationToken.None
        );
        revokedRead.IsSuccess.Should().BeFalse();
        revokedRead.Error.Code.Should().Be(ErrorCodes.NotFound);

        var revokedWrite = await _updateHandler.Handle(
            UpdateCmd(EncResB, "Mutate after revoke"),
            CancellationToken.None
        );
        revokedWrite.IsSuccess.Should().BeFalse();
        revokedWrite.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private SchedulableResource Resource(Guid id, string name, Guid profileId) =>
        new()
        {
            Id = id,
            TenantId = _tenantId,
            Name = name,
            FacilityResourceProfileId = profileId,
            IsDeleted = false,
        };

    private FacilityResourceProfileSummary Profile(
        Guid id,
        string name,
        Guid facilityId,
        Guid siteId
    ) => new(id, _tenantId, name, true, true, 1, facilityId, siteId);

    private void StubScope(Guid siteId, Guid facilityId, bool allowed) =>
        _scopeResolver
            .CanAccessAsync(
                _tenantId,
                Arg.Is<OperationalScopeTarget>(t =>
                    t.SiteId == siteId && t.FacilityId == facilityId
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(allowed);

    private static UpdateSchedulableResourceCommand UpdateCmd(
        string id,
        string name,
        string? desc = null
    ) => new(id, name, desc, null, false, "Court", 1, ResourceAllocationMode.SingleUnit, 1);
}
