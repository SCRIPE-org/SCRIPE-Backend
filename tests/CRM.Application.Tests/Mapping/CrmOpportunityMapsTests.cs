using System.Reflection;
using AstraFlow.Security;
using AwesomeAssertions;
using Core.Application.Abstractions;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests.Mapping;

/// <summary>
/// Unit tests for AstraFlow 2.3.0 compile-time source-generated mapping
/// and AstraFlow.Security sensitive data classification for CRM Opportunities (Deals).
/// </summary>
public class CrmOpportunityMapsTests
{
    private readonly IIdEncryptionService _idEncryption;

    public CrmOpportunityMapsTests()
    {
        _idEncryption = Substitute.For<IIdEncryptionService>();
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(x => $"enc-{x.Arg<Guid>():N}");
    }

    [Fact]
    public void ToResponse_FromCrmOpportunityModel_MapsAllPropertiesAccurately()
    {
        // Arrange
        var model = new CrmOpportunityModel
        {
            Id = "enc-opp-301",
            Title = "Kit Sponsor Deal 2026/2027",
            PipelineId = "enc-pip-01",
            StageId = "enc-stg-01",
            StageKey = "default.proposal",
            StageLabelEnSnapshot = "Proposal Sent",
            AccountId = "enc-acc-101",
            PartyId = "enc-pty-501",
            EstimatedAmount = 12000000m,
            CurrencyCode = "USD",
            CloseNotes = "Negotiations progressing with legal review.",
            LossReasonCode = "PriceTooHigh",
            ApprovalEvidenceRef = "sec-evid-9988",
            Status = "Open",
            StatusName = "Open",
            RowVersion = "AAAAAAAAB9k=",
            SolutionFitConfirmed = true,
            PrimaryContactRole = "Decision Maker",
        };

        // Act
        var response = model.ToResponse();

        // Assert
        response.Should().NotBeNull();
        response.Id.Should().Be("enc-opp-301");
        response.Title.Should().Be("Kit Sponsor Deal 2026/2027");
        response.PipelineId.Should().Be("enc-pip-01");
        response.StageKey.Should().Be("default.proposal");
        response.StageLabelEnSnapshot.Should().Be("Proposal Sent");
        response.AccountId.Should().Be("enc-acc-101");
        response.PartyId.Should().Be("enc-pty-501");
        response.EstimatedAmount.Should().Be(12000000m);
        response.CurrencyCode.Should().Be("USD");
        response.CloseNotes.Should().Be("Negotiations progressing with legal review.");
        response.ApprovalEvidenceRef.Should().Be("sec-evid-9988");
        response.Status.Should().Be("Open");
        response.SolutionFitConfirmed.Should().BeTrue();
        response.PrimaryContactRole.Should().Be("Decision Maker");
        response.RowVersion.Should().Be("AAAAAAAAB9k=");
    }

    [Fact]
    public void ToResponse_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        // Arrange
        CrmOpportunityModel? nullModel = null;

        // Act & Assert
        var act = () => nullModel!.ToResponse();
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ToListResponse_FromCrmOpportunityModel_MapsCompactListProperties()
    {
        // Arrange
        var model = new CrmOpportunityModel
        {
            Id = "enc-opp-list-01",
            Title = "Broadcast Rights Expansion",
            StageKey = "default.negotiation",
            StageLabelEnSnapshot = "Negotiation",
            EstimatedAmount = 45000000m,
            CurrencyCode = "SAR",
            Status = "Open",
        };

        // Act
        var listResponse = model.ToListResponse();

        // Assert
        listResponse.Should().NotBeNull();
        listResponse.Id.Should().Be("enc-opp-list-01");
        listResponse.Title.Should().Be("Broadcast Rights Expansion");
        listResponse.StageKey.Should().Be("default.negotiation");
        listResponse.StageLabelEnSnapshot.Should().Be("Negotiation");
        listResponse.EstimatedAmount.Should().Be(45000000m);
        listResponse.CurrencyCode.Should().Be("SAR");
        listResponse.Status.Should().Be("Open");
    }

    [Fact]
    public void ToListResponse_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        // Arrange
        CrmOpportunityModel? nullModel = null;

        // Act & Assert
        var act = () => nullModel!.ToListResponse();
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ToModel_FromDomainEntity_MapsScalarFieldsSafely()
    {
        // Arrange
        var oppId = Guid.NewGuid();
        var pipelineId = Guid.NewGuid();
        var stageId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var entity = new CrmOpportunity
        {
            Id = oppId,
            Title = "Youth Academy Title Sponsor",
            PipelineId = pipelineId,
            StageId = stageId,
            StageKey = "default.qualification",
            StageLabelEnSnapshot = "Qualification",
            AccountId = accountId,
            EstimatedAmount = 2500000m,
            CurrencyCode = "SAR",
            CloseNotes = "Initial sponsor interest expressed.",
            ApprovalEvidenceRef = "sec-evid-1234",
            Status = OpportunityStatus.Open,
            RowVersion = new byte[] { 9, 10, 11, 12 },
        };

        // Act
        var model = entity.ToModel(_idEncryption);

        // Assert
        model.Should().NotBeNull();
        model.Id.Should().Be($"enc-{oppId:N}");
        model.Title.Should().Be("Youth Academy Title Sponsor");
        model.PipelineId.Should().Be($"enc-{pipelineId:N}");
        model.StageId.Should().Be($"enc-{stageId:N}");
        model.StageKey.Should().Be("default.qualification");
        model.StageLabelEnSnapshot.Should().Be("Qualification");
        model.AccountId.Should().Be($"enc-{accountId:N}");
        model.EstimatedAmount.Should().Be(2500000m);
        model.CurrencyCode.Should().Be("SAR");
        model.CloseNotes.Should().Be("Initial sponsor interest expressed.");
        model.ApprovalEvidenceRef.Should().Be("sec-evid-1234");
        model.Status.Should().Be("Open");
        model.RowVersion.Should().Be(Convert.ToBase64String(new byte[] { 9, 10, 11, 12 }));
    }

    [Fact]
    public void ToOpportunityResponse_FromEntity_MapsThroughModelPipeline()
    {
        // Arrange
        var oppId = Guid.NewGuid();
        var pipelineId = Guid.NewGuid();
        var stageId = Guid.NewGuid();
        var entity = new CrmOpportunity
        {
            Id = oppId,
            Title = "Stadium Naming Rights",
            PipelineId = pipelineId,
            StageId = stageId,
            StageKey = "default.closed_won",
            StageLabelEnSnapshot = "Closed Won",
            EstimatedAmount = 100000000m,
            CurrencyCode = "USD",
            Status = OpportunityStatus.Won,
        };

        // Act
        var response = entity.ToOpportunityResponse(_idEncryption);

        // Assert
        response.Should().NotBeNull();
        response.Id.Should().Be($"enc-{oppId:N}");
        response.Title.Should().Be("Stadium Naming Rights");
        response.StageKey.Should().Be("default.closed_won");
        response.StageLabelEnSnapshot.Should().Be("Closed Won");
        response.EstimatedAmount.Should().Be(100000000m);
        response.CurrencyCode.Should().Be("USD");
        response.Status.Should().Be("Won");
    }

    [Fact]
    public void ToOpportunityListResponse_FromEntity_MapsThroughModelPipeline()
    {
        // Arrange
        var oppId = Guid.NewGuid();
        var pipelineId = Guid.NewGuid();
        var stageId = Guid.NewGuid();
        var entity = new CrmOpportunity
        {
            Id = oppId,
            Title = "Training Ground Advertising",
            PipelineId = pipelineId,
            StageId = stageId,
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            EstimatedAmount = 500000m,
            CurrencyCode = "EGP",
            Status = OpportunityStatus.Open,
        };

        // Act
        var listResponse = entity.ToOpportunityListResponse(_idEncryption);

        // Assert
        listResponse.Should().NotBeNull();
        listResponse.Id.Should().Be($"enc-{oppId:N}");
        listResponse.Title.Should().Be("Training Ground Advertising");
        listResponse.StageKey.Should().Be("default.discovery");
        listResponse.StageLabelEnSnapshot.Should().Be("Discovery");
        listResponse.EstimatedAmount.Should().Be(500000m);
        listResponse.CurrencyCode.Should().Be("EGP");
        listResponse.Status.Should().Be("Open");
    }

    [Fact]
    public void AstraFlowSecurity_SensitiveFields_DecoratedWithAstraSensitiveAttribute()
    {
        // Assert - OpportunityResponse sensitive fields
        typeof(OpportunityResponse)
            .GetProperty("CloseNotes")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull("OpportunityResponse.CloseNotes must be decorated with [AstraSensitive]");

        typeof(OpportunityResponse)
            .GetProperty("ApprovalEvidenceRef")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull("OpportunityResponse.ApprovalEvidenceRef must be decorated with [AstraSensitive]");

        // Assert - CrmOpportunityDto sensitive fields
        typeof(CrmOpportunityDto)
            .GetProperty("CloseNotes")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull("CrmOpportunityDto.CloseNotes must be decorated with [property: AstraSensitive]");

        typeof(CrmOpportunityDto)
            .GetProperty("ApprovalEvidenceRef")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull(
                "CrmOpportunityDto.ApprovalEvidenceRef must be decorated with [property: AstraSensitive]"
            );
    }
}
