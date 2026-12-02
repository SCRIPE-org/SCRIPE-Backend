using AstraFlow.Assertions;
using Core.Application.Abstractions;
using CRM.Application.Queries.Settings;
using TestCommon.Authorization;

namespace CRM.Application.Tests.Settings;

public sealed class CrmSettingsAndCatalogSecurityTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid CallerId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public void SettingsAndCatalogQueries_ShouldRequireCrmEnabledFeature()
    {
        IRequireFeature settings = new GetCrmSettingsQuery();
        IRequireFeature catalog = new GetCrmGovernanceCatalogQuery();

        settings.RequiredFeatureName.Should().Be("CRM.Enabled");
        catalog.RequiredFeatureName.Should().Be("CRM.Enabled");
    }

    [Fact]
    public async Task GetCrmGovernanceCatalog_ShouldRefuse_WhenTenantContextMissing()
    {
        var caller = FakeCurrentUser.Authenticated().WithId(CallerId);
        var handler = new GetCrmGovernanceCatalogQueryHandler(caller);

        var result = await handler.Handle(
            new GetCrmGovernanceCatalogQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("CRM_TENANT_CONTEXT_REQUIRED");
    }

    [Fact]
    public async Task GetCrmGovernanceCatalog_ShouldSucceed_ForValidTenantContext()
    {
        var caller = FakeCurrentUser
            .Authenticated()
            .WithId(CallerId)
            .ForTenant(TenantA)
            .WithPermissions("crm.overview.read");
        var handler = new GetCrmGovernanceCatalogQueryHandler(caller);

        var result = await handler.Handle(
            new GetCrmGovernanceCatalogQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeNull();
    }
}
