using AstraFlow.Mapper;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Commands;
using Venue.Application.DTOs;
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
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _resAId = Guid.NewGuid();
    private readonly Guid _resBId = Guid.NewGuid();
    private readonly Guid _resCId = Guid.NewGuid();

    private const string EncResA = "enc-res-a";
    private const string EncResB = "enc-res-b";
    private const string EncResC = "enc-res-c";
    private const string TamperedEncId = "tampered-bad-cipher";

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
    private readonly IMapper _mapper = Substitute.For<IMapper>();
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

    public VenueOperationalScopeEnforcementTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.TenantId.Returns(_tenantId);
        _l[Arg.Any<string>()].Returns("message");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("message");
        _l.NotFound(Arg.Any<string>()).Returns("Not found");
        _l.Entity(Arg.Any<string>()).Returns("Resource");

        // ID Encryption setup
        _idEncryption.TryDecrypt(EncResA).Returns(_resAId);
        _idEncryption.TryDecrypt(EncResB).Returns(_resBId);
        _idEncryption.TryDecrypt(EncResC).Returns(_resCId);
        _idEncryption.TryDecrypt(TamperedEncId).Returns((Guid?)null);

        // Resource entities
        _resA = new SchedulableResource
        {
            Id = _resAId,
            TenantId = _tenantId,
            Name = "Resource A",
            FacilityResourceProfileId = _profileAId,
            IsDeleted = false,
        };
        _resB = new SchedulableResource
        {
            Id = _resBId,
            TenantId = _tenantId,
            Name = "Resource B",
            FacilityResourceProfileId = _profileBId,
            IsDeleted = false,
        };
        _resC = new SchedulableResource
        {
            Id = _resCId,
            TenantId = _tenantId,
            Name = "Resource C (Unauthorized)",
            FacilityResourceProfileId = _profileCId,
            IsDeleted = false,
        };

        _repo.GetByIdAsync(_resAId, Arg.Any<CancellationToken>()).Returns(_resA);
        _repo.GetByIdAsync(_resBId, Arg.Any<CancellationToken>()).Returns(_resB);
        _repo.GetByIdAsync(_resCId, Arg.Any<CancellationToken>()).Returns(_resC);

        // Facility profile reader returns Site1/Facility1 for A and B; Site2/Facility2 for C
        _profileReader
            .GetByIdAsync(_tenantId, _profileAId, Arg.Any<CancellationToken>())
            .Returns(
                Result<FacilityResourceProfileSummary>.Success(
                    new FacilityResourceProfileSummary(
                        _profileAId,
                        _tenantId,
                        "Profile A",
                        true,
                        true,
                        1,
                        _facility1Id,
                        _site1Id
                    )
                )
            );

        _profileReader
            .GetByIdAsync(_tenantId, _profileBId, Arg.Any<CancellationToken>())
            .Returns(
                Result<FacilityResourceProfileSummary>.Success(
                    new FacilityResourceProfileSummary(
                        _profileBId,
                        _tenantId,
                        "Profile B",
                        true,
                        true,
                        1,
                        _facility1Id,
                        _site1Id
                    )
                )
            );

        _profileReader
            .GetByIdAsync(_tenantId, _profileCId, Arg.Any<CancellationToken>())
            .Returns(
                Result<FacilityResourceProfileSummary>.Success(
                    new FacilityResourceProfileSummary(
                        _profileCId,
                        _tenantId,
                        "Profile C",
                        true,
                        true,
                        1,
                        _facility2Id,
                        _site2Id
                    )
                )
            );

        // Scope Resolver: Grant allows Site1/Facility1 (covering A & B), denies Site2/Facility2 (C)
        _scopeResolver
            .CanAccessAsync(
                _tenantId,
                Arg.Is<OperationalScopeTarget>(t =>
                    t.SiteId == _site1Id && t.FacilityId == _facility1Id
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        _scopeResolver
            .CanAccessAsync(
                _tenantId,
                Arg.Is<OperationalScopeTarget>(t =>
                    t.SiteId == _site2Id && t.FacilityId == _facility2Id
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        _guard = new VenueOperationalScopeGuard(_currentUser, _profileReader, _scopeResolver, _l);

        _readHandler = new GetSchedulableResourceByIdQueryHandler(
            _repo,
            _idEncryption,
            _mapper,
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
            _mapper,
            _l,
            _scopeResolver,
            _currentUser
        );
    }

    [Fact]
    public async Task CollectionFiltering_IncludesAuthorizedResourcesAAndB_ExcludesUnauthorizedResourceC()
    {
        // Setup candidate targets in repository as tuples (SiteId, FacilityId, ResourceId)
        IReadOnlyList<(Guid SiteId, Guid FacilityId, Guid ResourceId)> allTargets =
        [
            (_site1Id, _facility1Id, _resAId),
            (_site1Id, _facility1Id, _resBId),
            (_site2Id, _facility2Id, _resCId),
        ];
        _repo.GetAllTargetsAsync(_tenantId, Arg.Any<CancellationToken>()).Returns(allTargets);

        // Scope Resolver resolves accessible IDs from candidate scope targets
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

        var query = new GetSchedulableResourcesQuery(1, 100);

        var result = await _listHandler.Handle(query, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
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

    [Fact]
    public async Task DirectRead_AllowsAuthorizedResourcesAAndB_DeniesUnauthorizedResourceCWithIndistinguishableNotFound()
    {
        _mapper
            .Map<SchedulableResourceResponse>(_resA)
            .Returns(
                new SchedulableResourceResponse(
                    EncResA,
                    "prof-a",
                    "Resource A",
                    null,
                    null,
                    false,
                    "Court",
                    1,
                    null,
                    PublicationStatus.Draft,
                    null,
                    null,
                    "ready",
                    DateTime.UtcNow,
                    null
                )
            );
        _mapper
            .Map<SchedulableResourceResponse>(_resB)
            .Returns(
                new SchedulableResourceResponse(
                    EncResB,
                    "prof-b",
                    "Resource B",
                    null,
                    null,
                    false,
                    "Court",
                    1,
                    null,
                    PublicationStatus.Draft,
                    null,
                    null,
                    "ready",
                    DateTime.UtcNow,
                    null
                )
            );

        // Read Resource A (Authorized) -> Success
        var resultA = await _readHandler.Handle(
            new GetSchedulableResourceByIdQuery(EncResA),
            CancellationToken.None
        );
        resultA.IsSuccess.Should().BeTrue();
        resultA.Value.Name.Should().Be("Resource A");

        // Read Resource B (Authorized) -> Success
        var resultB = await _readHandler.Handle(
            new GetSchedulableResourceByIdQuery(EncResB),
            CancellationToken.None
        );
        resultB.IsSuccess.Should().BeTrue();
        resultB.Value.Name.Should().Be("Resource B");

        // Read Resource C (Unauthorized) -> Fails with NotFound (no metadata leakage)
        var resultC = await _readHandler.Handle(
            new GetSchedulableResourceByIdQuery(EncResC),
            CancellationToken.None
        );
        resultC.IsSuccess.Should().BeFalse();
        resultC.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task DirectWrite_AllowsAuthorizedResourceA_DeniesUnauthorizedResourceCWithoutMutation()
    {
        var updateA = new UpdateSchedulableResourceCommand(
            EncResA,
            "Updated A",
            "Desc",
            null,
            false,
            "Court",
            1,
            ResourceAllocationMode.SingleUnit,
            1
        );

        var resultA = await _updateHandler.Handle(updateA, CancellationToken.None);
        resultA.IsSuccess.Should().BeTrue();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        _unitOfWork.ClearReceivedCalls();

        // Direct write on Resource C (Unauthorized) -> Fails with NotFound
        var updateC = new UpdateSchedulableResourceCommand(
            EncResC,
            "Updated C (Attacked)",
            "Desc",
            null,
            false,
            "Court",
            1,
            ResourceAllocationMode.SingleUnit,
            1
        );

        var resultC = await _updateHandler.Handle(updateC, CancellationToken.None);
        resultC.IsSuccess.Should().BeFalse();
        resultC.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DirectDelete_AllowsAuthorizedResourceA_DeniesUnauthorizedResourceCWithoutDeletion()
    {
        var deleteA = new DeleteSchedulableResourceCommand(EncResA);
        var resultA = await _deleteHandler.Handle(deleteA, CancellationToken.None);
        resultA.IsSuccess.Should().BeTrue();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        _unitOfWork.ClearReceivedCalls();

        var deleteC = new DeleteSchedulableResourceCommand(EncResC);
        var resultC = await _deleteHandler.Handle(deleteC, CancellationToken.None);
        resultC.IsSuccess.Should().BeFalse();
        resultC.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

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
            new UpdateSchedulableResourceCommand(
                TamperedEncId,
                "Hacked",
                null,
                null,
                false,
                "Court",
                1,
                ResourceAllocationMode.SingleUnit,
                1
            ),
            CancellationToken.None
        );
        updateTampered.IsSuccess.Should().BeFalse();
        updateTampered.Error.Code.Should().Be(ErrorCodes.InvalidId);

        await _repo.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AccessRevocation_WhenGrantRevoked_ImmediatelyCutsOffAccessToResourceB()
    {
        // 1. Initially Resource B is authorized
        _mapper
            .Map<SchedulableResourceResponse>(_resB)
            .Returns(
                new SchedulableResourceResponse(
                    EncResB,
                    "prof-b",
                    "Resource B",
                    null,
                    null,
                    false,
                    "Court",
                    1,
                    null,
                    PublicationStatus.Draft,
                    null,
                    null,
                    "ready",
                    DateTime.UtcNow,
                    null
                )
            );

        var initialRead = await _readHandler.Handle(
            new GetSchedulableResourceByIdQuery(EncResB),
            CancellationToken.None
        );
        initialRead.IsSuccess.Should().BeTrue();

        // 2. Lifecycle event: Scope grant is revoked or expired for Site1/Facility1
        _scopeResolver
            .CanAccessAsync(
                _tenantId,
                Arg.Is<OperationalScopeTarget>(t =>
                    t.SiteId == _site1Id && t.FacilityId == _facility1Id
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        // 3. Subsequent Direct Read on Resource B -> Immediately denied with NotFound
        var revokedRead = await _readHandler.Handle(
            new GetSchedulableResourceByIdQuery(EncResB),
            CancellationToken.None
        );
        revokedRead.IsSuccess.Should().BeFalse();
        revokedRead.Error.Code.Should().Be(ErrorCodes.NotFound);

        // 4. Subsequent Direct Write on Resource B -> Immediately denied with NotFound
        var revokedWrite = await _updateHandler.Handle(
            new UpdateSchedulableResourceCommand(
                EncResB,
                "Mutate after revoke",
                null,
                null,
                false,
                "Court",
                1,
                ResourceAllocationMode.SingleUnit,
                1
            ),
            CancellationToken.None
        );
        revokedWrite.IsSuccess.Should().BeFalse();
        revokedWrite.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
