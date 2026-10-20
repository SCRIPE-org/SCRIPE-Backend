using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Application.Tests.Persistence;

public sealed class OrganizationCoreAuditRedactionMetadataTests
{
    [Fact]
    public void Site_address_is_redacted_from_audit_payloads()
    {
        var property = typeof(Site).GetProperty(nameof(Site.Address));
        Assert.NotNull(property);
        Assert.True(property!.IsDefined(typeof(AuditRedactedAttribute), true));
    }
}
