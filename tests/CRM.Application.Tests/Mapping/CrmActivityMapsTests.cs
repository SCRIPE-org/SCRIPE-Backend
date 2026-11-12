using System.Reflection;
using AstraFlow.Security;
using AwesomeAssertions;
using Core.Application.Abstractions;
using CRM.Application.DTOs.Activities;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests.Mapping;

/// <summary>
/// Unit tests for AstraFlow 2.3.0 compile-time source-generated mapping
/// and AstraFlow.Security sensitive data classification for CRM Sales Activities.
/// </summary>
public class CrmActivityMapsTests
{
    private readonly IIdEncryptionService _idEncryption;

    public CrmActivityMapsTests()
    {
        _idEncryption = Substitute.For<IIdEncryptionService>();
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(x => $"enc-{x.Arg<Guid>():N}");
    }

    [Fact]
    public void ToResponse_FromCrmActivityModel_MapsAllPropertiesAccurately()
    {
        // Arrange
        var model = new CrmActivityModel
        {
            ActivityId = "enc-act-401",
            LeadId = "enc-lead-101",
            AccountId = "enc-acc-201",
            OpportunityId = "enc-opp-301",
            ActivityKind = "Note",
            Summary = "Contract Terms Review",
            BodyText = "Discussed payment milestones and VIP box allocations.",
            WorkItemRefId = "enc-wi-01",
            WorkItemStatus = "InProgress",
            CommunicationRefId = "enc-comm-01",
            CommunicationDeliveryStatus = "Sent",
            ActorUserId = "enc-usr-01",
            ActorDisplaySnapshot = "Tarek Hamed",
        };

        // Act
        var response = model.ToResponse();

        // Assert
        response.Should().NotBeNull();
        response.ActivityId.Should().Be("enc-act-401");
        response.LeadId.Should().Be("enc-lead-101");
        response.AccountId.Should().Be("enc-acc-201");
        response.OpportunityId.Should().Be("enc-opp-301");
        response.ActivityKind.Should().Be("Note");
        response.Summary.Should().Be("Contract Terms Review");
        response.BodyText.Should().Be("Discussed payment milestones and VIP box allocations.");
        response.WorkItemRefId.Should().Be("enc-wi-01");
        response.WorkItemStatus.Should().Be("InProgress");
        response.CommunicationRefId.Should().Be("enc-comm-01");
        response.CommunicationDeliveryStatus.Should().Be("Sent");
        response.ActorUserId.Should().Be("enc-usr-01");
        response.ActorDisplaySnapshot.Should().Be("Tarek Hamed");
    }

    [Fact]
    public void ToResponse_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        // Arrange
        CrmActivityModel? nullModel = null;

        // Act & Assert
        var act = () => nullModel!.ToResponse();
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ToListResponse_FromCrmActivityModel_MapsCompactListProperties()
    {
        // Arrange
        var model = new CrmActivityModel
        {
            ActivityId = "enc-act-list-01",
            ActivityKind = "Note",
            Summary = "On-site Venue Inspection",
            BodyText = "Touring main pitch and broadcasting booths.",
            ActorDisplaySnapshot = "Amr El-Sulaya",
        };

        // Act
        var listResponse = model.ToListResponse();

        // Assert
        listResponse.Should().NotBeNull();
        listResponse.ActivityId.Should().Be("enc-act-list-01");
        listResponse.ActivityKind.Should().Be("Note");
        listResponse.Summary.Should().Be("On-site Venue Inspection");
        listResponse.BodyText.Should().Be("Touring main pitch and broadcasting booths.");
        listResponse.ActorDisplaySnapshot.Should().Be("Amr El-Sulaya");
    }

    [Fact]
    public void ToListResponse_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        // Arrange
        CrmActivityModel? nullModel = null;

        // Act & Assert
        var act = () => nullModel!.ToListResponse();
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ToModel_FromDomainEntity_MapsScalarFieldsSafely()
    {
        // Arrange
        var actId = Guid.NewGuid();
        var leadId = Guid.NewGuid();
        var oppId = Guid.NewGuid();
        var entity = new CrmSalesActivity
        {
            Id = actId,
            LeadId = leadId,
            OpportunityId = oppId,
            ActivityKind = SalesActivityKind.Note,
            Summary = "Proposal Follow-up",
            BodyText = "Sent revised commercial schedule for youth academy.",
            ActorDisplaySnapshot = "Mohamed Salah",
        };

        // Act
        var model = entity.ToModel(_idEncryption, bodyText: null, workItemStatus: "Done");

        // Assert
        model.Should().NotBeNull();
        model.ActivityId.Should().Be($"enc-{actId:N}");
        model.LeadId.Should().Be($"enc-{leadId:N}");
        model.OpportunityId.Should().Be($"enc-{oppId:N}");
        model.ActivityKind.Should().Be("Note");
        model.Summary.Should().Be("Proposal Follow-up");
        model.BodyText.Should().Be("Sent revised commercial schedule for youth academy.");
        model.ActorDisplaySnapshot.Should().Be("Mohamed Salah");
        model.WorkItemStatus.Should().Be("Done");
    }

    [Fact]
    public void ToActivityResponse_FromEntity_MapsThroughModelPipeline()
    {
        // Arrange
        var actId = Guid.NewGuid();
        var entity = new CrmSalesActivity
        {
            Id = actId,
            ActivityKind = SalesActivityKind.Note,
            Summary = "Prepare Matchday Protocol",
            BodyText = "Ensure security clearance badges are issued.",
            ActorDisplaySnapshot = "Ali Maaloul",
        };

        // Act
        var response = entity.ToActivityResponse(_idEncryption);

        // Assert
        response.Should().NotBeNull();
        response.ActivityId.Should().Be($"enc-{actId:N}");
        response.ActivityKind.Should().Be("Note");
        response.Summary.Should().Be("Prepare Matchday Protocol");
        response.BodyText.Should().Be("Ensure security clearance badges are issued.");
        response.ActorDisplaySnapshot.Should().Be("Ali Maaloul");
    }

    [Fact]
    public void ToActivityListResponse_FromEntity_MapsThroughModelPipeline()
    {
        // Arrange
        var actId = Guid.NewGuid();
        var entity = new CrmSalesActivity
        {
            Id = actId,
            ActivityKind = SalesActivityKind.Note,
            Summary = "Pre-match Briefing Call",
            BodyText = "Call with referee delegation.",
            ActorDisplaySnapshot = "Percy Tau",
        };

        // Act
        var listResponse = entity.ToActivityListResponse(_idEncryption);

        // Assert
        listResponse.Should().NotBeNull();
        listResponse.ActivityId.Should().Be($"enc-{actId:N}");
        listResponse.ActivityKind.Should().Be("Note");
        listResponse.Summary.Should().Be("Pre-match Briefing Call");
        listResponse.BodyText.Should().Be("Call with referee delegation.");
        listResponse.ActorDisplaySnapshot.Should().Be("Percy Tau");
    }

    [Fact]
    public void AstraFlowSecurity_BodyText_DecoratedWithAstraSensitiveAttribute()
    {
        // Assert - ActivityResponse BodyText
        typeof(ActivityResponse)
            .GetProperty("BodyText")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull("ActivityResponse.BodyText must be decorated with [AstraSensitive]");

        // Assert - ActivityListResponse BodyText
        typeof(ActivityListResponse)
            .GetProperty("BodyText")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull("ActivityListResponse.BodyText must be decorated with [AstraSensitive]");

        // Assert - SalesActivityDto BodyText
        typeof(SalesActivityDto)
            .GetProperty("BodyText")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull("SalesActivityDto.BodyText must be decorated with [property: AstraSensitive]");
    }
}
