using API.Controllers.CRM;
using AstraFlow.Mediator;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Leads.Commands;
using CRM.Application.Leads.DTOs;
using CRM.Application.Opportunities.DTOs;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Xunit;

namespace API.UnitTests.Controllers;

public sealed class CrmLeadsControllerTests
{
    private readonly ISender _mediator = Substitute.For<ISender>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();

    public CrmLeadsControllerTests()
    {
        _idEncryption.TryDecrypt(Arg.Any<string>()).Returns(ci =>
        {
            var s = ci.Arg<string>();
            if (string.IsNullOrWhiteSpace(s)) return null;
            if (s.StartsWith("enc_") && Guid.TryParse(s[4..], out var g)) return g;
            if (Guid.TryParse(s, out var direct)) return direct;
            return null;
        });

        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => "enc_" + ci.Arg<Guid>().ToString("N"));
    }

    [Fact]
    public async Task ConvertLead_WhenInitialConversion_Returns201CreatedWithResultDto()
    {
        // Arrange
        var leadGuid = Guid.NewGuid();
        var oppGuid = Guid.NewGuid();
        var encLeadId = "enc_" + leadGuid.ToString("N");

        var lead = new CrmLead
        {
            Id = leadGuid,
            Title = "Premier League Expansion",
            CompanyName = "Al Ahly Commercial",
            Status = LeadStatus.Converted,
            ConvertedOpportunityId = oppGuid,
            RowVersion = new byte[] { 1, 2, 3 }
        };

        var opp = new CrmOpportunity
        {
            Id = oppGuid,
            Title = "Premier League Expansion Deal",
            LeadId = leadGuid,
            PipelineId = Guid.NewGuid(),
            StageId = Guid.NewGuid(),
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            Status = OpportunityStatus.Open,
            RowVersion = new byte[] { 4, 5, 6 }
        };

        var leadDto = CrmLeadDtoMapper.MapToDto(lead, new HashSet<string>(), _idEncryption, isReplay: false);
        var oppDto = CrmOpportunityDtoMapper.MapToDto(opp, new HashSet<string>(), _idEncryption, isReplay: false);
        var convertResult = new ConvertLeadResultDto(leadDto, oppDto);

        _mediator.Send(Arg.Any<ConvertLeadToOpportunityCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<ConvertLeadResultDto>.Success(convertResult));

        var httpContext = new DefaultHttpContext();
        var controller = new LeadsController(_mediator, _idEncryption)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        var request = new ConvertLeadRequestDto(
            OpportunityTitle: "Premier League Expansion Deal",
            EstimatedAmount: 500000m,
            CurrencyCode: "USD",
            TargetStageKey: "default.discovery",
            TargetCloseDate: DateTime.UtcNow.AddMonths(1),
            DealKind: DealKind.NewBusiness,
            DirectCreateRationale: null,
            ExpectedRowVersion: "AAAAAA=="
        );

        // Act
        var response = await controller.ConvertLead(encLeadId, request, "idem_test_new_convert", CancellationToken.None);

        // Assert
        response.Should().BeOfType<ObjectResult>();
        var objectResult = (ObjectResult)response;
        objectResult.StatusCode.Should().Be(StatusCodes.Status201Created);
        objectResult.Value.Should().Be(convertResult);
        httpContext.Response.Headers.ContainsKey("Idempotency-Replayed").Should().BeFalse();
    }

    [Fact]
    public async Task ConvertLead_WhenIdempotencyReplay_Returns200OkWithIdempotencyReplayedHeader()
    {
        // Arrange
        var leadGuid = Guid.NewGuid();
        var oppGuid = Guid.NewGuid();
        var encLeadId = "enc_" + leadGuid.ToString("N");

        var lead = new CrmLead
        {
            Id = leadGuid,
            Title = "Premier League Expansion",
            CompanyName = "Al Ahly Commercial",
            Status = LeadStatus.Converted,
            ConvertedOpportunityId = oppGuid,
            RowVersion = new byte[] { 1, 2, 3 }
        };

        var opp = new CrmOpportunity
        {
            Id = oppGuid,
            Title = "Premier League Expansion Deal",
            LeadId = leadGuid,
            PipelineId = Guid.NewGuid(),
            StageId = Guid.NewGuid(),
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            Status = OpportunityStatus.Open,
            RowVersion = new byte[] { 4, 5, 6 }
        };

        var leadDto = CrmLeadDtoMapper.MapToDto(lead, new HashSet<string>(), _idEncryption, isReplay: true);
        var oppDto = CrmOpportunityDtoMapper.MapToDto(opp, new HashSet<string>(), _idEncryption, isReplay: true);
        var convertResult = new ConvertLeadResultDto(leadDto, oppDto);

        _mediator.Send(Arg.Any<ConvertLeadToOpportunityCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<ConvertLeadResultDto>.Success(convertResult));

        var httpContext = new DefaultHttpContext();
        var controller = new LeadsController(_mediator, _idEncryption)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        var request = new ConvertLeadRequestDto(
            OpportunityTitle: "Premier League Expansion Deal",
            EstimatedAmount: 500000m,
            CurrencyCode: "USD",
            TargetStageKey: "default.discovery",
            TargetCloseDate: DateTime.UtcNow.AddMonths(1),
            DealKind: DealKind.NewBusiness,
            DirectCreateRationale: null,
            ExpectedRowVersion: "AAAAAA=="
        );

        // Act
        var response = await controller.ConvertLead(encLeadId, request, "idem_test_replay_convert", CancellationToken.None);

        // Assert
        response.Should().BeOfType<OkObjectResult>();
        var okResult = (OkObjectResult)response;
        okResult.StatusCode.Should().Be(StatusCodes.Status200OK);
        okResult.Value.Should().Be(convertResult);
        httpContext.Response.Headers["Idempotency-Replayed"].ToString().Should().Be("true");
    }

    [Fact]
    public async Task ConvertLead_WhenInvalidEncryptedId_ReturnsBadRequest()
    {
        // Arrange
        var httpContext = new DefaultHttpContext();
        var controller = new LeadsController(_mediator, _idEncryption)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        var request = new ConvertLeadRequestDto(
            OpportunityTitle: "Premier League Expansion Deal",
            EstimatedAmount: 500000m,
            CurrencyCode: "USD",
            TargetStageKey: "default.discovery",
            TargetCloseDate: DateTime.UtcNow.AddMonths(1),
            DealKind: DealKind.NewBusiness,
            DirectCreateRationale: null,
            ExpectedRowVersion: "AAAAAA=="
        );

        // Act
        var response = await controller.ConvertLead("invalid_encrypted_id", request, "idem_bad_id", CancellationToken.None);

        // Assert
        response.Should().BeOfType<BadRequestObjectResult>();
    }
}
