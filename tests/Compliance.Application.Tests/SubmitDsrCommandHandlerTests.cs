using System;
using System.Threading;
using System.Threading.Tasks;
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
using Xunit;
using CoreSubjectType = Core.Application.Abstractions.Compliance.SubjectType;
using SubjectType = Compliance.Domain.Enums.SubjectType;

namespace Compliance.Application.Tests;

public sealed class SubmitDsrCommandHandlerTests
{
    private readonly IDataSubjectRequestRepository _dsrRepo =
        Substitute.For<IDataSubjectRequestRepository>();
    private readonly IRegulationProfileRepository _regulationRepo =
        Substitute.For<IRegulationProfileRepository>();
    private readonly IComplianceUnitOfWork _uow = Substitute.For<IComplianceUnitOfWork>();
    private readonly IIdEncryptionService _enc = Substitute.For<IIdEncryptionService>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IDsrSubjectOwnershipVerifier _ownershipVerifier =
        Substitute.For<IDsrSubjectOwnershipVerifier>();

    private SubmitDsrCommandHandler CreateHandler(Guid? homeTenantId = null)
    {
        _featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);
        _ownershipVerifier
            .VerifySubjectAsync(
                Arg.Any<Guid>(),
                Arg.Any<CoreSubjectType>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new DsrSubjectOwnershipResult(true, homeTenantId, false));

        return new SubmitDsrCommandHandler(
            _dsrRepo,
            _regulationRepo,
            _uow,
            _enc,
            _featureChecker,
            _ownershipVerifier
        );
    }

    [Fact]
    public async Task Handle_ShouldSubmitDsrSuccessfully_WhenRegulationExists()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var subjectId = Guid.NewGuid();
        var regulationId = Guid.NewGuid();
        var regulationCode = "GDPR";

        var regulation = new RegulationProfile
        {
            Id = regulationId,
            Code = regulationCode,
            DsrDeadlineDays = 30,
        };

        _regulationRepo
            .GetByCodeAsync(regulationCode, Arg.Any<CancellationToken>())
            .Returns(regulation);

        _enc.Encrypt(Arg.Any<Guid>()).Returns("encrypted-dsr-id");

        var handler = CreateHandler(tenantId);
        var command = new SubmitDsrCommand(
            TenantId: tenantId,
            SubjectType: SubjectType.CustomerAccount,
            SubjectId: subjectId,
            SubjectEmail: "subject@example.test",
            RequestType: DsrRequestType.Export,
            RegulationCode: regulationCode,
            RequesterNotes: "Test Notes"
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("encrypted-dsr-id");

        await _dsrRepo
            .Received(1)
            .AddAsync(Arg.Any<DataSubjectRequest>(), Arg.Any<CancellationToken>());
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenRegulationDoesNotExist()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        var subjectId = Guid.NewGuid();
        var regulationCode = "UNKNOWN";

        _regulationRepo
            .GetByCodeAsync(regulationCode, Arg.Any<CancellationToken>())
            .Returns((RegulationProfile?)null);

        var handler = CreateHandler(tenantId);
        var command = new SubmitDsrCommand(
            TenantId: tenantId,
            SubjectType: SubjectType.CustomerAccount,
            SubjectId: subjectId,
            SubjectEmail: "subject@example.test",
            RequestType: DsrRequestType.Export,
            RegulationCode: regulationCode,
            RequesterNotes: null
        );

        // Act
        var result = await handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Contain("NotFound");

        await _dsrRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<DataSubjectRequest>(), Arg.Any<CancellationToken>());
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
