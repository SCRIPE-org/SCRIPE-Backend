using System.Reflection;
using AstraFlow.Security;
using AwesomeAssertions;
using CRM.Application.DTOs.Contacts;
using CRM.Application.DTOs.Leads;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using Xunit;

namespace CRM.Application.Tests.Mapping;

/// <summary>
/// Comprehensive test suite for AstraFlow 2.3.0 compile-time source-generated mapping
/// and AstraFlow.Security field-level classification in CRM.Application.
/// </summary>
public class CrmLeadMapsTests
{
    [Fact]
    public void ToResponse_FromCrmLeadModel_MapsAllScalarPropertiesAccurately()
    {
        // Arrange
        var model = new CrmLeadModel
        {
            Id = "lead-c1982bfe",
            Title = "Annual Pitch Licensing",
            FirstName = "Youssef",
            LastName = "Hassan",
            FullName = "Youssef Hassan",
            CompanyName = "Al-Ahly Academy",
            Email = "youssef.hassan@alahly.eg",
            Phone = "+201001234567",
            Status = "Working",
            Source = "Referral",
            EstimatedValue = 150000m,
            Currency = "SAR",
            Notes = "Intake inquiry for youth championship facilities.",
            StageKey = "lead.working",
            CreatedAt = new DateTime(2026, 11, 10, 12, 0, 0, DateTimeKind.Utc),
        };

        // Act - Call AstraFlow compile-time generated mapper
        var response = model.ToResponse();

        // Assert - Verify exact value assignment with zero reflection
        response.Should().NotBeNull();
        response.Id.Should().Be("lead-c1982bfe");
        response.Title.Should().Be("Annual Pitch Licensing");
        response.FirstName.Should().Be("Youssef");
        response.LastName.Should().Be("Hassan");
        response.FullName.Should().Be("Youssef Hassan");
        response.CompanyName.Should().Be("Al-Ahly Academy");
        response.Email.Should().Be("youssef.hassan@alahly.eg");
        response.Phone.Should().Be("+201001234567");
        response.Status.Should().Be("Working");
        response.Source.Should().Be("Referral");
        response.EstimatedValue.Should().Be(150000m);
        response.Currency.Should().Be("SAR");
        response.Notes.Should().Be("Intake inquiry for youth championship facilities.");
        response.StageKey.Should().Be("lead.working");
    }

    [Fact]
    public void ToResponse_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        // Arrange
        CrmLeadModel? nullModel = null;

        // Act & Assert
        var act = () => nullModel!.ToResponse();
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ToListResponse_FromCrmLeadModel_MapsCompactListPropertiesAccurately()
    {
        // Arrange
        var model = new CrmLeadModel
        {
            Id = "lead-list-001",
            Title = "Tournament Slot Booking",
            FullName = "Nour El-Sherbini",
            CompanyName = "Gezira Club",
            Email = "nour@gezira.eg",
            Phone = "+201112223334",
            Status = "Qualified",
            EstimatedValue = 85000m,
            Currency = "SAR",
            StageKey = "lead.qualified",
            CreatedAt = new DateTime(2026, 11, 10, 14, 30, 0, DateTimeKind.Utc),
        };

        // Act - Call AstraFlow compile-time generated mapper
        var listResponse = model.ToListResponse();

        // Assert
        listResponse.Should().NotBeNull();
        listResponse.Id.Should().Be("lead-list-001");
        listResponse.Title.Should().Be("Tournament Slot Booking");
        listResponse.FullName.Should().Be("Nour El-Sherbini");
        listResponse.CompanyName.Should().Be("Gezira Club");
        listResponse.Email.Should().Be("nour@gezira.eg");
        listResponse.Phone.Should().Be("+201112223334");
        listResponse.Status.Should().Be("Qualified");
        listResponse.EstimatedValue.Should().Be(85000m);
        listResponse.Currency.Should().Be("SAR");
        listResponse.StageKey.Should().Be("lead.qualified");
    }

    [Fact]
    public void ToListResponse_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        // Arrange
        CrmLeadModel? nullModel = null;

        // Act & Assert
        var act = () => nullModel!.ToListResponse();
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ToModel_FromDomainEntity_MapsAllSafeScalarProperties()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var entity = new CrmLead
        {
            Id = leadId,
            Title = "Private Training Ground Rental",
            FirstName = "Mohamed",
            LastName = "Salah",
            CompanyName = "Nagrig FC",
            Email = "mohamed@nagrig.eg",
            Phone = "+201200000000",
            Status = LeadStatus.Working,
            Source = "Website",
            EstimatedValue = 500000m,
            Currency = "SAR",
            Notes = "VIP inquiry for seasonal training pitch.",
            StageKey = "lead.working",
            CreatedAt = new DateTime(2026, 11, 10, 8, 0, 0, DateTimeKind.Utc),
        };

        // Act
        var model = entity.ToModel();

        // Assert
        model.Should().NotBeNull();
        model.Id.Should().Be(leadId.ToString("D"));
        model.Title.Should().Be("Private Training Ground Rental");
        model.FirstName.Should().Be("Mohamed");
        model.LastName.Should().Be("Salah");
        model.FullName.Should().Be("Mohamed Salah");
        model.CompanyName.Should().Be("Nagrig FC");
        model.Email.Should().Be("mohamed@nagrig.eg");
        model.Phone.Should().Be("+201200000000");
        model.Status.Should().Be("Working");
        model.Source.Should().Be("Website");
        model.EstimatedValue.Should().Be(500000m);
        model.Currency.Should().Be("SAR");
        model.Notes.Should().Be("VIP inquiry for seasonal training pitch.");
        model.StageKey.Should().Be("lead.working");
    }

    [Fact]
    public void ToLeadResponse_FromDomainEntity_DirectMapping_ProducesAccurateResponse()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var entity = new CrmLead
        {
            Id = leadId,
            Title = "Youth Academy Partnership",
            FirstName = "Tarek",
            LastName = "Hamed",
            CompanyName = "Zamalek Sports",
            Email = "tarek@zamalek.eg",
            Phone = "+201099998888",
            Status = LeadStatus.New,
            Source = "Inbound",
            EstimatedValue = 90000m,
            Currency = "SAR",
            Notes = "Partnership exploration for academy league.",
            StageKey = "lead.new",
            CreatedAt = new DateTime(2026, 11, 10, 10, 0, 0, DateTimeKind.Utc),
        };

        // Act - Call end-to-end entity mapping extension
        var response = entity.ToLeadResponse();

        // Assert
        response.Should().NotBeNull();
        response.Id.Should().Be(leadId.ToString("D"));
        response.Title.Should().Be("Youth Academy Partnership");
        response.FirstName.Should().Be("Tarek");
        response.LastName.Should().Be("Hamed");
        response.FullName.Should().Be("Tarek Hamed");
        response.CompanyName.Should().Be("Zamalek Sports");
        response.Email.Should().Be("tarek@zamalek.eg");
        response.Phone.Should().Be("+201099998888");
        response.Status.Should().Be("New");
        response.EstimatedValue.Should().Be(90000m);
    }

    [Fact]
    public void ToLeadListResponse_FromDomainEntity_DirectMapping_ProducesAccurateListResponse()
    {
        // Arrange
        var leadId = Guid.NewGuid();
        var entity = new CrmLead
        {
            Id = leadId,
            Title = "Court Slot Hold",
            FirstName = "Karim",
            LastName = "Benzema",
            CompanyName = "Ittihad FC",
            Email = "karim@ittihad.sa",
            Phone = "+966501112233",
            Status = LeadStatus.Qualified,
            EstimatedValue = 350000m,
            Currency = "SAR",
            StageKey = "lead.qualified",
            CreatedAt = new DateTime(2026, 11, 10, 11, 0, 0, DateTimeKind.Utc),
        };

        // Act
        var listResponse = entity.ToLeadListResponse();

        // Assert
        listResponse.Should().NotBeNull();
        listResponse.Id.Should().Be(leadId.ToString("D"));
        listResponse.Title.Should().Be("Court Slot Hold");
        listResponse.FullName.Should().Be("Karim Benzema");
        listResponse.CompanyName.Should().Be("Ittihad FC");
        listResponse.Email.Should().Be("karim@ittihad.sa");
        listResponse.Phone.Should().Be("+966501112233");
        listResponse.Status.Should().Be("Qualified");
        listResponse.EstimatedValue.Should().Be(350000m);
    }

    [Fact]
    public void CrmLeadDto_And_LeadResponse_SensitiveFields_DecoratedWithAstraSensitiveAttribute()
    {
        // Assert - LeadResponse PII fields
        typeof(LeadResponse)
            .GetProperty("Email")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull("LeadResponse.Email must be decorated with [AstraSensitive]");

        typeof(LeadResponse)
            .GetProperty("Phone")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull("LeadResponse.Phone must be decorated with [AstraSensitive]");

        // Assert - LeadListResponse PII fields
        typeof(LeadListResponse)
            .GetProperty("Email")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull("LeadListResponse.Email must be decorated with [AstraSensitive]");

        typeof(LeadListResponse)
            .GetProperty("Phone")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull("LeadListResponse.Phone must be decorated with [AstraSensitive]");

        // Assert - CrmLeadDto PII fields
        typeof(CrmLeadDto)
            .GetProperty("Email")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull("CrmLeadDto.Email must be decorated with [property: AstraSensitive]");

        typeof(CrmLeadDto)
            .GetProperty("Phone")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull("CrmLeadDto.Phone must be decorated with [property: AstraSensitive]");

        typeof(CrmLeadDto)
            .GetProperty("SubmissionMessage")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull(
                "CrmLeadDto.SubmissionMessage must be decorated with [property: AstraSensitive]"
            );

        // Assert - CrmContactDto PII fields
        typeof(CrmContactDto)
            .GetProperty("Email")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull("CrmContactDto.Email must be decorated with [property: AstraSensitive]");

        typeof(CrmContactDto)
            .GetProperty("Phone")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull("CrmContactDto.Phone must be decorated with [property: AstraSensitive]");
    }
}
