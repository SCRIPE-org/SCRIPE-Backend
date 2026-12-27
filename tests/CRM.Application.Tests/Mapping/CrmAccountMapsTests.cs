using System.Reflection;
using AstraFlow.Assertions;
using AstraFlow.Security;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using CRM.Application.DTOs.Accounts;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using NSubstitute;
using Xunit;

namespace CRM.Application.Tests.Mapping;

/// <summary>
/// Unit tests for AstraFlow 2.4.7 compile-time source-generated mapping
/// and AstraFlow.Security sensitive data classification for CRM Accounts.
/// </summary>
public class CrmAccountMapsTests
{
    private readonly IIdEncryptionService _idEncryption;

    public CrmAccountMapsTests()
    {
        _idEncryption = Substitute.For<IIdEncryptionService>();
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(x => $"enc-{x.Arg<Guid>():N}");
    }

    [Fact]
    public void ToResponse_FromCrmAccountModel_MapsAllPropertiesAccurately()
    {
        // Arrange
        var model = new CrmAccountModel
        {
            Id = "enc-acc-101",
            CanonicalContactId = "enc-contact-101",
            ContactTypeSnapshot = "Organization",
            ContactLegalNameEn = "Al-Ahly Sports Club",
            ContactLegalNameAr = "النادي الأهلي المصري",
            CommercialTierCode = "Tier1",
            PreferredCurrencyCode = "SAR",
            OwnerUserId = "enc-user-01",
            OwnerTeamId = "enc-team-01",
            CommercialNotes = "Confidential board-level sponsorship discussions.",
            LinkedContactsCount = 5,
            ActiveOpportunitiesCount = 3,
            RowVersion = "AAAAAAAAB9k=",
        };

        // Act
        var response = model.ToResponse();

        // Assert
        response.Should().NotBeNull();
        response.Id.Should().Be("enc-acc-101");
        response.CanonicalContactId.Should().Be("enc-contact-101");
        response.ContactTypeSnapshot.Should().Be("Organization");
        response.ContactLegalNameEn.Should().Be("Al-Ahly Sports Club");
        response.ContactLegalNameAr.Should().Be("النادي الأهلي المصري");
        response.CommercialTierCode.Should().Be("Tier1");
        response.PreferredCurrencyCode.Should().Be("SAR");
        response.OwnerUserId.Should().Be("enc-user-01");
        response.OwnerTeamId.Should().Be("enc-team-01");
        response.CommercialNotes.Should().Be("Confidential board-level sponsorship discussions.");
        response.LinkedContactsCount.Should().Be(5);
        response.ActiveOpportunitiesCount.Should().Be(3);
        response.RowVersion.Should().Be("AAAAAAAAB9k=");
    }

    [Fact]
    public void ToResponse_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        // Arrange
        CrmAccountModel? nullModel = null;

        // Act & Assert
        var act = () => nullModel!.ToResponse();
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ToListResponse_FromCrmAccountModel_MapsCompactListProperties()
    {
        // Arrange
        var model = new CrmAccountModel
        {
            Id = "enc-acc-list-01",
            CanonicalContactId = "enc-contact-list-01",
            ContactLegalNameEn = "Zamalek SC",
            CommercialTierCode = "Tier2",
            PreferredCurrencyCode = "EGP",
            LinkedContactsCount = 2,
            ActiveOpportunitiesCount = 1,
        };

        // Act
        var listResponse = model.ToListResponse();

        // Assert
        listResponse.Should().NotBeNull();
        listResponse.Id.Should().Be("enc-acc-list-01");
        listResponse.CanonicalContactId.Should().Be("enc-contact-list-01");
        listResponse.ContactLegalNameEn.Should().Be("Zamalek SC");
        listResponse.CommercialTierCode.Should().Be("Tier2");
        listResponse.PreferredCurrencyCode.Should().Be("EGP");
        listResponse.LinkedContactsCount.Should().Be(2);
        listResponse.ActiveOpportunitiesCount.Should().Be(1);
    }

    [Fact]
    public void ToListResponse_WhenSourceIsNull_ThrowsArgumentNullException()
    {
        // Arrange
        CrmAccountModel? nullModel = null;

        // Act & Assert
        var act = () => nullModel!.ToListResponse();
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ToModel_FromDomainEntity_MapsScalarFieldsSafely()
    {
        // Arrange
        var accountId = Guid.NewGuid();
        var canonicalContactId = Guid.NewGuid();
        var entity = new CrmAccountContactRef
        {
            Id = accountId,
            CanonicalContactId = canonicalContactId,
            ContactTypeSnapshot = ContactTypeSnapshot.Organization,
            CommercialTierCode = "Tier1",
            PreferredCurrencyCode = "USD",
            CommercialNotes = "Commercial partnership proposal for winter camp.",
            RowVersion = new byte[] { 1, 2, 3, 4 },
        };

        var summary = new CrmContactMaskedSummaryDto(
            canonicalContactId,
            "Pyramids FC",
            "نادي بيراميدز",
            "Organization",
            true
        );

        // Act
        var model = entity.ToModel(
            _idEncryption,
            summary,
            linkedContactsCount: 4,
            activeOpportunitiesCount: 2
        );

        // Assert
        model.Should().NotBeNull();
        model.Id.Should().Be($"enc-{accountId:N}");
        model.CanonicalContactId.Should().Be($"enc-{canonicalContactId:N}");
        model.ContactTypeSnapshot.Should().Be("Organization");
        model.ContactLegalNameEn.Should().Be("Pyramids FC");
        model.ContactLegalNameAr.Should().Be("نادي بيراميدز");
        model.CommercialTierCode.Should().Be("Tier1");
        model.PreferredCurrencyCode.Should().Be("USD");
        model.CommercialNotes.Should().Be("Commercial partnership proposal for winter camp.");
        model.LinkedContactsCount.Should().Be(4);
        model.ActiveOpportunitiesCount.Should().Be(2);
        model.RowVersion.Should().Be(Convert.ToBase64String(new byte[] { 1, 2, 3, 4 }));
    }

    [Fact]
    public void ToAccountResponse_FromEntity_MapsThroughModelPipeline()
    {
        // Arrange
        var accountId = Guid.NewGuid();
        var canonicalContactId = Guid.NewGuid();
        var entity = new CrmAccountContactRef
        {
            Id = accountId,
            CanonicalContactId = canonicalContactId,
            ContactTypeSnapshot = ContactTypeSnapshot.Organization,
            CommercialTierCode = "VIP",
            PreferredCurrencyCode = "SAR",
            CommercialNotes = "Board agreement signed.",
        };

        var summary = new CrmContactMaskedSummaryDto(
            canonicalContactId,
            "Al-Hilal SFC",
            "نادي الهلال",
            "Organization",
            true
        );

        // Act
        var response = entity.ToAccountResponse(
            _idEncryption,
            summary,
            linkedContactsCount: 8,
            activeOpportunitiesCount: 4
        );

        // Assert
        response.Should().NotBeNull();
        response.Id.Should().Be($"enc-{accountId:N}");
        response.ContactLegalNameEn.Should().Be("Al-Hilal SFC");
        response.CommercialTierCode.Should().Be("VIP");
        response.PreferredCurrencyCode.Should().Be("SAR");
        response.CommercialNotes.Should().Be("Board agreement signed.");
        response.LinkedContactsCount.Should().Be(8);
        response.ActiveOpportunitiesCount.Should().Be(4);
    }

    [Fact]
    public void ToAccountListResponse_FromEntity_MapsThroughModelPipeline()
    {
        // Arrange
        var accountId = Guid.NewGuid();
        var canonicalContactId = Guid.NewGuid();
        var entity = new CrmAccountContactRef
        {
            Id = accountId,
            CanonicalContactId = canonicalContactId,
            ContactTypeSnapshot = ContactTypeSnapshot.Organization,
            CommercialTierCode = "Tier1",
            PreferredCurrencyCode = "SAR",
        };

        var summary = new CrmContactMaskedSummaryDto(
            canonicalContactId,
            "Al-Nassr FC",
            null,
            "Organization",
            true
        );

        // Act
        var listResponse = entity.ToAccountListResponse(
            _idEncryption,
            summary,
            linkedContactsCount: 3,
            activeOpportunitiesCount: 2
        );

        // Assert
        listResponse.Should().NotBeNull();
        listResponse.Id.Should().Be($"enc-{accountId:N}");
        listResponse.ContactLegalNameEn.Should().Be("Al-Nassr FC");
        listResponse.CommercialTierCode.Should().Be("Tier1");
        listResponse.PreferredCurrencyCode.Should().Be("SAR");
        listResponse.LinkedContactsCount.Should().Be(3);
        listResponse.ActiveOpportunitiesCount.Should().Be(2);
    }

    [Fact]
    public void AstraFlowSecurity_CommercialNotes_DecoratedWithAstraSensitiveAttribute()
    {
        // Assert - AccountResponse CommercialNotes
        typeof(AccountResponse)
            .GetProperty("CommercialNotes")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull();

        // Assert - CrmAccountDto CommercialNotes
        typeof(CrmAccountDto)
            .GetProperty("CommercialNotes")!
            .GetCustomAttribute<AstraSensitiveAttribute>()
            .Should()
            .NotBeNull();
    }
}
