using CRM.Domain.Interfaces;

namespace CRM.Application.Tests.TestDoubles;

public class TestCrmScopedRecord : ICrmScopedRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? TenantId { get; set; }
    public bool IsDeleted { get; set; }
    public Guid? OwnerUserId { get; set; }
    public Guid? OwnerTeamId { get; set; }
}
