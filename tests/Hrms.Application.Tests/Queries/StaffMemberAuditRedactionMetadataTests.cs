using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Application.Tests.Queries;

public sealed class StaffMemberAuditRedactionMetadataTests
{
    [Fact]
    public void Staff_personal_values_are_marked_for_audit_redaction()
    {
        AssertRedacted(nameof(StaffMember.FirstName));
        AssertRedacted(nameof(StaffMember.LastName));
        AssertRedacted(nameof(StaffMember.Email));
    }

    private static void AssertRedacted(string propertyName)
    {
        var property = typeof(StaffMember).GetProperty(propertyName);
        Assert.NotNull(property);
        Assert.True(
            property!.IsDefined(typeof(AuditRedactedAttribute), inherit: true),
            $"StaffMember.{propertyName} must not be copied into entity-change audit payloads."
        );
    }
}
