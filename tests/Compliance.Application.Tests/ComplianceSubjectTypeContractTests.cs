using System.Text.Json;
using System.Text.Json.Serialization;
using AstraFlow.Assertions;
using Compliance.Application.DTOs;
using Compliance.Application.Queries.Dsr;
using Compliance.Domain.Entities;
using Compliance.Domain.Enums;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Compliance;
using Core.Application.Common;
using NSubstitute;
using Xunit;
using CoreSubjectType = Core.Application.Abstractions.Compliance.SubjectType;
using DomainSubjectType = Compliance.Domain.Enums.SubjectType;
using TestCommon.Authorization;

namespace Compliance.Application.Tests;

public sealed class ComplianceSubjectTypeContractTests
{
    private static readonly JsonSerializerOptions StringEnumOptions = new(
        JsonSerializerDefaults.Web
    )
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public void SubjectType_PreservesDatabaseOrdinals_AcrossCoreAndComplianceEnums()
    {
        ((int)DomainSubjectType.User).Should().Be(0);
        ((int)DomainSubjectType.CustomerAccount).Should().Be(1);
        ((int)CoreSubjectType.User).Should().Be(0);
        ((int)CoreSubjectType.CustomerAccount).Should().Be(1);
    }

    [Theory]
    [InlineData("User", DomainSubjectType.User)]
    [InlineData("CustomerAccount", DomainSubjectType.CustomerAccount)]
    public void SubmitDsrRequest_AcceptsCanonicalSubjectTypeWireNames(
        string wireName,
        DomainSubjectType expected
    )
    {
        var json =
            $$"""{"requestType":"Export","regulationCode":"GDPR","requesterNotes":null,"subjectId":null,"subjectEmail":null,"subjectType":"{{wireName}}"}""";

        var parsed = JsonSerializer.Deserialize<SubmitDsrRequest>(json, StringEnumOptions);

        parsed.Should().NotBeNull();
        parsed!.SubjectType.Should().Be(expected);
    }

    [Theory]
    [InlineData(RetiredIdentityContract.SubjectType)]
    [InlineData(RetiredIdentityContract.PrincipalType)]
    public void SubmitDsrRequest_RejectsRetiredSubjectTypeWireName(string legacyName)
    {
        var json =
            $$"""{"requestType":"Export","regulationCode":"GDPR","requesterNotes":null,"subjectId":null,"subjectEmail":null,"subjectType":"{{legacyName}}"}""";

        Action act = () => JsonSerializer.Deserialize<SubmitDsrRequest>(json, StringEnumOptions);

        act.Should().Throw<JsonException>();
    }

    [Theory]
    [InlineData(true, DomainSubjectType.CustomerAccount)]
    [InlineData(false, DomainSubjectType.User)]
    public async Task DownloadExport_RefusesCrossSubjectTypeSelfServiceAccess(
        bool callerIsOperationalUser,
        DomainSubjectType dsrSubjectType
    )
    {
        var tenantId = Guid.NewGuid();
        var subjectId = Guid.NewGuid();
        var dsrId = Guid.NewGuid();

        var dsrRepo = Substitute.For<IDataSubjectRequestRepository>();
        dsrRepo
            .GetByIdAsync(dsrId, Arg.Any<CancellationToken>())
            .Returns(
                new DataSubjectRequest
                {
                    Id = dsrId,
                    TenantId = tenantId,
                    SubjectId = subjectId,
                    SubjectType = dsrSubjectType,
                    SubjectEmail = "subject@club.test",
                    RequestType = DsrRequestType.Export,
                    Status = DsrStatus.Completed,
                    ExportDataJson = "{\"ok\":true}",
                    ExportGeneratedAt = DateTime.UtcNow,
                }
            );

        var caller = Substitute.For<ICurrentUser>();
        caller.IsAuthenticated.Returns(true);
        caller.Id.Returns(subjectId);
        caller.IsOperationalUser.Returns(callerIsOperationalUser);
        caller.TenantId.Returns(tenantId);
        caller.EffectiveTenantId.Returns(tenantId);
        caller.ClaimTenantId.Returns(tenantId);

        var verifier = Substitute.For<IDsrSubjectOwnershipVerifier>();
        verifier
            .VerifySubjectAsync(
                subjectId,
                (CoreSubjectType)dsrSubjectType,
                Arg.Any<CancellationToken>()
            )
            .Returns(new DsrSubjectOwnershipResult(true, tenantId, false));

        var handler = new GetDsrExportDownloadQueryHandler(
            dsrRepo,
            caller,
            subjectOwnershipVerifier: verifier
        );

        var result = await handler.Handle(
            new GetDsrExportDownloadQuery(dsrId, tenantId),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }
}
