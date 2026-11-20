using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Security;
using Core.Domain.ReferenceData;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Mapping;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using NSubstitute;

namespace Identity.Application.Tests.Seeding;

public sealed class TenantKindContractTests
{
    private static SecureIdMapper CreateSecureIdMapper()
    {
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.Encrypt(Arg.Any<Guid>()).Returns(ci => $"enc-{ci.Arg<Guid>()}");
        return new SecureIdMapper(new ScripeSecureIdCodec(encryption));
    }

    [Fact]
    public void NewTenant_DefaultsToCustomerAndNotInternal()
    {
        var tenant = new Tenant { Name = "Acme", Code = "ACME" };

        tenant.Kind.Should().Be(TenantKind.Customer);
        tenant.IsInternal.Should().BeFalse();

        tenant.Kind = TenantKind.Internal;
        tenant.IsInternal.Should().BeTrue();
    }

    [Fact]
    public void InternalTenantConstants_ExposeCanonicalIdentifiersAndDefaults()
    {
        InternalTenantConstants
            .ScripeTenantId.Should()
            .Be(new Guid("10000000-0000-4000-a000-000000000001"));
        InternalTenantConstants
            .ScripeTenantAdminId.Should()
            .Be(new Guid("10000000-0000-4000-a000-000000000002"));
        InternalTenantConstants
            .ScripeTenantId.Should()
            .NotBe(InternalTenantConstants.ScripeTenantAdminId);
        InternalTenantConstants.ScripeTenantCode.Should().Be("SCRIPE");
        InternalTenantConstants.ScripeTenantName.Should().Be("SCRIPE");
        InternalTenantConstants.ScripeTenantSuperAdminRoleCode.Should().Be("T_SCRIPE_SA");
        InternalTenantConstants.ScripeTenantAdminUsername.Should().Be("scripeadmin");
        InternalTenantConstants.ScripePrimarySubdomain.Should().Be("scripe.admin.scripe.org");
        InternalTenantConstants.ScripeInternalEditionName.Should().Be("scripe-internal");
        InternalTenantConstants.DefaultScripeTenantAdminEmail.Should().Be("seif@scripe.org");
        InternalTenantConstants.PlatformSuperAdminEmail.Should().Be("admin-seif@scripe.org");
        InternalTenantConstants
            .DefaultScripeTenantAdminEmail.Should()
            .NotBe(InternalTenantConstants.PlatformSuperAdminEmail);
        InternalTenantConstants.ScripeCountryCode.Should().Be("EG");
        InternalTenantConstants.ScripeTimeZone.Should().Be("Africa/Cairo");
        InternalTenantConstants.ScripeCurrencyCode.Should().Be("EGP");
    }

    [Fact]
    public void TenantMaps_ToResponseAndToListResponse_PopulateTenantKind()
    {
        var ids = CreateSecureIdMapper();
        var mapper = Substitute.For<IMapper>();
        mapper.Map<List<TenantTreeNode>>(Arg.Any<object>()).Returns(new List<TenantTreeNode>());

        var internalTenant = new Tenant
        {
            Id = InternalTenantConstants.ScripeTenantId,
            Name = InternalTenantConstants.ScripeTenantName,
            Code = InternalTenantConstants.ScripeTenantCode,
            Kind = TenantKind.Internal,
            CountryCode = InternalTenantConstants.ScripeCountryCode,
            TimeZone = InternalTenantConstants.ScripeTimeZone,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };

        var customerTenant = new Tenant
        {
            Id = Guid.NewGuid(),
            Name = "Ahly Club",
            Code = "AHLY",
            Kind = TenantKind.Customer,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };

        var internalResponse = internalTenant.ToResponse(ids);
        var internalListResponse = internalTenant.ToListResponse(ids);
        var internalTreeNode = internalTenant.ToTreeNode(ids, mapper);

        internalResponse.TenantKind.Should().Be(nameof(TenantKind.Internal));
        internalListResponse.TenantKind.Should().Be(nameof(TenantKind.Internal));
        internalTreeNode.TenantKind.Should().Be(nameof(TenantKind.Internal));

        customerTenant.ToResponse(ids).TenantKind.Should().Be(nameof(TenantKind.Customer));
        customerTenant.ToListResponse(ids).TenantKind.Should().Be(nameof(TenantKind.Customer));
        customerTenant.ToTreeNode(ids, mapper).TenantKind.Should().Be(nameof(TenantKind.Customer));
    }

    [Fact]
    public void TenantBasicInfo_DefaultsIsInternalToFalseAndCountryCodeToNull()
    {
        var info = new TenantBasicInfo(Guid.NewGuid(), "Acme", "ACME");

        info.IsInternal.Should().BeFalse();
        info.CountryCode.Should().BeNull();
    }
}
