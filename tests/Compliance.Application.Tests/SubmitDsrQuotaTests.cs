using System.Linq.Expressions;
using AstraFlow.Assertions;
using Compliance.Application.Abstractions;
using Compliance.Application.Commands.Dsr;
using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Compliance;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using CoreSubjectType = Core.Application.Abstractions.Compliance.SubjectType;
using SubjectType = Compliance.Domain.Enums.SubjectType;

namespace Compliance.Application.Tests;

public sealed class SubmitDsrQuotaTests
{
    [Fact]
    public async Task Handle_ShouldUseDeclaredFeatureKey_AndRejectAtQuota()
    {
        var tenantId = Guid.NewGuid();
        var dsrRepo = Substitute.For<IDataSubjectRequestRepository>();
        var regulationRepo = Substitute.For<IRegulationProfileRepository>();
        var unitOfWork = Substitute.For<IComplianceUnitOfWork>();
        var encryption = Substitute.For<IIdEncryptionService>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        var ownershipVerifier = Substitute.For<IDsrSubjectOwnershipVerifier>();

        ownershipVerifier
            .VerifySubjectAsync(
                Arg.Any<Guid>(),
                Arg.Any<CoreSubjectType>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new DsrSubjectOwnershipResult(true, tenantId, false));

        featureChecker
            .GetLimitAsync(
                tenantId,
                "Compliance.Dsr.MaxActivePerTenant",
                Arg.Any<CancellationToken>()
            )
            .Returns(2);
        dsrRepo
            .CountAsync(
                Arg.Any<Expression<Func<DataSubjectRequest, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(2);

        var handler = new SubmitDsrCommandHandler(
            dsrRepo,
            regulationRepo,
            unitOfWork,
            encryption,
            featureChecker,
            ownershipVerifier
        );
        var command = new SubmitDsrCommand(
            tenantId,
            SubjectType.CustomerAccount,
            Guid.NewGuid(),
            "subject@example.test",
            DsrRequestType.Export,
            "GDPR",
            null
        );

        var result = await handler.Handle(command, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.QuotaExceeded);
        await featureChecker
            .Received(1)
            .GetLimitAsync(
                tenantId,
                "Compliance.Dsr.MaxActivePerTenant",
                Arg.Any<CancellationToken>()
            );
        await dsrRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<DataSubjectRequest>(), Arg.Any<CancellationToken>());
    }
}
