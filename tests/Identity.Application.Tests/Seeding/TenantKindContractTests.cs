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
        var guidMembers = typeof(InternalTenantConstants)
            .GetFields()
            .Where(f => f.FieldType == typeof(Guid))
            .Select(f => f.Name)
            .Concat(
                typeof(InternalTenantConstants)
                    .GetProperties()
                    .Where(p => p.PropertyType == typeof(Guid))
                    .Select(p => p.Name)
            )
            .ToList();

        guidMembers
            .Should()
            .BeEmpty(
                "production internal tenant and admin identifiers must be generated dynamically rather than hardcoded"
            );
        InternalTenantConstants.ScripeTenantCode.Should().Be("SCRIPE");
        InternalTenantConstants.ScripeTenantName.Should().Be("SCRIPE");
        InternalTenantConstants.ScripeTenantSuperAdminRoleCode.Should().Be("T_SCRIPE_SA");
        InternalTenantConstants.ScripeTenantAdminUsername.Should().Be("scripeadmin");
        InternalTenantConstants.PlatformSuperAdminUsername.Should().Be("superadmin");
        InternalTenantConstants.ScripePrimarySubdomain.Should().Be("scripe.admin.scripe.org");
        InternalTenantConstants.ScripeInternalEditionName.Should().Be("scripe-internal");
        InternalTenantConstants.DefaultScripeTenantAdminEmail.Should().Be("admin-seif@scripe.org");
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
            Id = Guid.NewGuid(),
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
