using System.Reflection;
using AstraFlow.Assertions;
using AstraFlow.Security;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using CRM.Application.DTOs.Contacts;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests.Mapping;

/// <summary>
/// Unit tests for AstraFlow 2.4.7 compile-time source-generated mapping
/// and AstraFlow.Security sensitive data classification for CRM Contacts.
/// </summary>
public class CrmContactMapsTests
{
    private readonly IIdEncryptionService _idEncryption;

    public CrmContactMapsTests()
    {
        _idEncryption = Substitute.For<IIdEncryptionService>();
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(x => $"enc-{x.Arg<Guid>():N}");
    }

    [Fact]
    public void ToResponse_FromCrmContactModel_MapsAllPropertiesAccurately()
    {
        // Arrange
        var model = new CrmContactModel
        {
            Id = "enc-cnt-201",
            PersonContactId = "enc-contact-201",
            PrimaryAccountId = "enc-acc-101",
            PrimaryAccountNameEn = "Al-Ahly SC",
            PrimaryAccountNameAr = "النادي الأهلي",
            PersonLegalNameEn = "Tarek Hamed",
            PersonLegalNameAr = "طارق حامد",
            JobTitleSnapshot = "Operations Director",
            DepartmentName = "Football Operations",
            OwnerUserId = "enc-usr-01",
            OwnerTeamId = "enc-team-01",
            CommercialNotes = "Direct negotiator for venue lease agreements.",
            Email = "tarek.hamed@zamalek.org",
            Phone = "+201012345678",
            RowVersion = "AAAAAAAAB9k=",
        };

        // Act
        var response = model.ToResponse();

        // Assert
        response.Should().NotBeNull();
        response.Id.Should().Be("enc-cnt-201");
        response.PersonContactId.Should().Be("enc-contact-201");
        response.PrimaryAccountId.Should().Be("enc-acc-101");
        response.PrimaryAccountNameEn.Should().Be("Al-Ahly SC");
        response.PrimaryAccountNameAr.Should().Be("النادي الأهلي");
        response.PersonLegalNameEn.Should().Be("Tarek Hamed");
        response.PersonLegalNameAr.Should().Be("طارق حامد");
        response.JobTitleSnapshot.Should().Be("Operations Director");
        response.DepartmentName.Should().Be("Football Operations");
        response.CommercialNotes.Should().Be("Direct negotiator for venue lease agreements.");
        response.Email.Should().Be("tarek.hamed@zamalek.org");
        response.Phone.Should().Be("+201012345678");
        response.RowVersion.Should().Be("AAAAAAAAB9k=");
    }

    [Fact]
    public void ToResponse_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        // Arrange
        CrmContactModel? nullModel = null;

        // Act & Assert
        var act = () => nullModel!.ToResponse();
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ToListResponse_FromCrmContactModel_MapsCompactListProperties()
    {
        // Arrange
        var model = new CrmContactModel
        {
            Id = "enc-cnt-list-01",
            PersonLegalNameEn = "Amr El-Sulaya",
            JobTitleSnapshot = "Technical Coordinator",
            PrimaryAccountNameEn = "Al-Ahly SC",
            Email = "amr@alahly.eg",
            Phone = "+201098765432",
        };

        // Act
        var listResponse = model.ToListResponse();

        // Assert
        listResponse.Should().NotBeNull();
        listResponse.Id.Should().Be("enc-cnt-list-01");
        listResponse.PersonLegalNameEn.Should().Be("Amr El-Sulaya");
        listResponse.JobTitleSnapshot.Should().Be("Technical Coordinator");
        listResponse.PrimaryAccountNameEn.Should().Be("Al-Ahly SC");
        listResponse.Email.Should().Be("amr@alahly.eg");
        listResponse.Phone.Should().Be("+201098765432");
    }

    [Fact]
    public void ToListResponse_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        // Arrange
        CrmContactModel? nullModel = null;

        // Act & Assert
        var act = () => nullModel!.ToListResponse();
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ToModel_FromDomainEntity_MapsScalarFieldsSafely()
    {
        // Arrange
        var contactId = Guid.NewGuid();
        var personContactId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var entity = new CrmPersonContactRef
        {
            Id = contactId,
            PersonContactId = personContactId,
            PrimaryAccountId = accountId,
            JobTitleSnapshot = "Academy Ambassador",
            DepartmentName = "Youth Development",
            CommercialNotes = "Commercial ambassador for regional summer cup.",
            RowVersion = new byte[] { 5, 6, 7, 8 },
        };

        var personSummary = new CrmContactMaskedSummaryDto(
            personContactId,
            "Ali Maaloul",
            "علي معلول",
            "Person",
            true
        );

        var accountSummary = new CrmContactMaskedSummaryDto(
            accountId,
            "Al-Ahly SC",
            "النادي الأهلي",
            "Organization",
            true
        );

        // Act
        var model = entity.ToModel(
            _idEncryption,
            personSummary,
            accountSummary,
            email: "ali.maaloul@alahly.eg",
            phone: "+21698765432"
        );

        // Assert
        model.Should().NotBeNull();
        model.Id.Should().Be($"enc-{contactId:N}");
        model.PersonContactId.Should().Be($"enc-{personContactId:N}");
        model.PrimaryAccountId.Should().Be($"enc-{accountId:N}");
        model.PrimaryAccountNameEn.Should().Be("Al-Ahly SC");
        model.PersonLegalNameEn.Should().Be("Ali Maaloul");
        model.PersonLegalNameAr.Should().Be("علي معلول");
        model.JobTitleSnapshot.Should().Be("Academy Ambassador");
        model.DepartmentName.Should().Be("Youth Development");
        model.CommercialNotes.Should().Be("Commercial ambassador for regional summer cup.");
        model.Email.Should().Be("ali.maaloul@alahly.eg");
        model.Phone.Should().Be("+21698765432");
        model.RowVersion.Should().Be(Convert.ToBase64String(new byte[] { 5, 6, 7, 8 }));
    }

    [Fact]
    public void ToContactResponse_FromEntity_MapsThroughModelPipeline()
    {
        // Arrange
        var contactId = Guid.NewGuid();
        var personContactId = Guid.NewGuid();
        var entity = new CrmPersonContactRef
        {
            Id = contactId,
            PersonContactId = personContactId,
            JobTitleSnapshot = "Liaison Officer",
        };

        var personSummary = new CrmContactMaskedSummaryDto(
            personContactId,
            "Percy Tau",
            null,
            "Person",
            true
        );

        // Act
        var response = entity.ToContactResponse(
            _idEncryption,
            personSummary,
            accountSummary: null,
            email: "percy@alahly.eg",
            phone: "+27821234567"
        );

        // Assert
        response.Should().NotBeNull();
        response.Id.Should().Be($"enc-{contactId:N}");
        response.PersonLegalNameEn.Should().Be("Percy Tau");
        response.JobTitleSnapshot.Should().Be("Liaison Officer");
        response.Email.Should().Be("percy@alahly.eg");
        response.Phone.Should().Be("+27821234567");
    }

    [Fact]
    public void ToContactListResponse_FromEntity_MapsThroughModelPipeline()
    {
        // Arrange
        var contactId = Guid.NewGuid();
        var personContactId = Guid.NewGuid();
        var entity = new CrmPersonContactRef
        {
            Id = contactId,
            PersonContactId = personContactId,
            JobTitleSnapshot = "Commercial Representative",
        };

        var personSummary = new CrmContactMaskedSummaryDto(
            personContactId,
            "Emam Ashour",
            null,
            "Person",
            true
        );

        // Act
        var listResponse = entity.ToContactListResponse(
            _idEncryption,
            personSummary,
            accountSummary: null,
            email: "emam@alahly.eg",
            phone: "+201011223344"
        );

        // Assert
        listResponse.Should().NotBeNull();
        listResponse.Id.Should().Be($"enc-{contactId:N}");
        listResponse.PersonLegalNameEn.Should().Be("Emam Ashour");
        listResponse.JobTitleSnapshot.Should().Be("Commercial Representative");
        listResponse.Email.Should().Be("emam@alahly.eg");
        listResponse.Phone.Should().Be("+201011223344");
    }

    [Fact]
    public void AstraFlowSecurity_SensitiveFields_DecoratedWithAstraSensitiveAttribute()
    {
        // Assert - ContactResponse PII/Sensitive fields
        typeof(ContactResponse)
            .GetProperty("Email")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull();
        typeof(ContactResponse)
            .GetProperty("Phone")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull();
        typeof(ContactResponse)
            .GetProperty("CommercialNotes")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull();

        // Assert - ContactListResponse PII fields
        typeof(ContactListResponse)
            .GetProperty("Email")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull();
        typeof(ContactListResponse)
            .GetProperty("Phone")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull();

        // Assert - CrmContactDto CommercialNotes
        typeof(CrmContactDto)
            .GetProperty("CommercialNotes")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull();
    }
}
