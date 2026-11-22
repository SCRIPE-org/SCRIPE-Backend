using System.Linq.Expressions;
using AstraFlow.Assertions;
using Compliance.Application.Abstractions;
using Compliance.Application.Commands.Dsr;
using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;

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
            featureChecker
        );
        var command = new SubmitDsrCommand(
            tenantId,
            SubjectType.User,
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
