using AstraFlow.Assertions;
using Compliance.Application.Abstractions;
using Compliance.Application.Commands.Dsr;
using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Compliance;
using Core.Application.Common;
using NSubstitute;
using CoreSubjectType = Core.Application.Abstractions.Compliance.SubjectType;
using SubjectType = Compliance.Domain.Enums.SubjectType;

namespace Compliance.Application.Tests;

/// <summary>
/// DataSubjectRequest.TenantId is nullable with an explicit "null means platform-level/global
/// DSR, spanning every tenant the data subject has interacted with" design (see the doc comment
/// on DataSubjectRequest.TenantId) -- a genuine GDPR Art. 15/17 scenario, mirroring the
/// RetentionPolicy fix. The Submit handler used to check Compliance.Dsr.MaxActivePerTenant
/// against request.TenantId unconditionally, with the controller coalescing a no-tenant caller
/// to Guid.Empty first -- so with the default limit of 0, every global DSR submission was
/// rejected outright. The quota now only applies when there IS a real tenant (mirrors
/// CreateRetentionPolicyCommandHandler), and a null TenantId flows all the way through,
/// unmodified, to the persisted entity.
/// </summary>
public sealed class SubmitDsrNoTenantTests
{
    private readonly IDataSubjectRequestRepository _dsrRepo =
        Substitute.For<IDataSubjectRequestRepository>();
    private readonly IRegulationProfileRepository _regulationRepo =
        Substitute.For<IRegulationProfileRepository>();
    private readonly IComplianceUnitOfWork _unitOfWork = Substitute.For<IComplianceUnitOfWork>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IDsrSubjectOwnershipVerifier _ownershipVerifier =
        Substitute.For<IDsrSubjectOwnershipVerifier>();
    private readonly SubmitDsrCommandHandler _handler;

    public SubmitDsrNoTenantTests()
    {
        _handler = new SubmitDsrCommandHandler(
            _dsrRepo,
            _regulationRepo,
            _unitOfWork,
            _enc,
            _featureChecker,
            _ownershipVerifier
        );
        _ownershipVerifier
            .VerifySubjectAsync(
                Arg.Any<Guid>(),
                Arg.Any<CoreSubjectType>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new DsrSubjectOwnershipResult(true, null, false));
        _regulationRepo
            .GetByCodeAsync("GDPR", Arg.Any<CancellationToken>())
            .Returns(
                new RegulationProfile
                {
                    Id = Guid.NewGuid(),
                    Code = "GDPR",
                    Name = "General Data Protection Regulation",
                    DsrDeadlineDays = 30,
                }
            );
        _enc.Encrypt(Arg.Any<Guid>()).Returns("encrypted-dsr-id");
    }

    private static SubmitDsrCommand Command(Guid? tenantId) =>
        new(
            TenantId: tenantId,
            SubjectType: SubjectType.Admin,
            SubjectId: Guid.NewGuid(),
            SubjectEmail: "subject@example.test",
            RequestType: DsrRequestType.Export,
            RegulationCode: "GDPR",
            RequesterNotes: null
        );

    [Fact]
    public async Task Handle_NoTenantContext_SkipsQuotaCheck_AndSubmitsGenuineGlobalDsr()
    {
        DataSubjectRequest? saved = null;
        await _dsrRepo.AddAsync(
            Arg.Do<DataSubjectRequest>(d => saved = d),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(Command(tenantId: null), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        saved.Should().NotBeNull();
        saved!.TenantId.Should().BeNull();

        // The real bug: previously the controller coalesced the no-tenant case to Guid.Empty and
        // the handler DID call GetLimitAsync against that fake tenant, sharing one fake
        // platform-wide quota bucket (default limit 0) across every no-tenant caller.
        await _featureChecker.DidNotReceiveWithAnyArgs().GetLimitAsync(default, default!, default);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WithTenantContext_StillChecksQuota()
    {
        // Sanity check that the Pattern-B skip only applies to the no-tenant case -- a real
        // tenant's quota check still runs exactly as before (see SubmitDsrQuotaTests for the
        // reject-at-limit path).
        var tenantId = Guid.NewGuid();
        _ownershipVerifier
            .VerifySubjectAsync(
                Arg.Any<Guid>(),
                Arg.Any<CoreSubjectType>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new DsrSubjectOwnershipResult(true, tenantId, false));
        _featureChecker
            .GetLimitAsync(
                tenantId,
                "Compliance.Dsr.MaxActivePerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);

        var result = await _handler.Handle(Command(tenantId), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _featureChecker
            .Received(1)
            .GetLimitAsync(
                tenantId,
                "Compliance.Dsr.MaxActivePerTenant",
                Arg.Any<CancellationToken>()
            );
    }
}
