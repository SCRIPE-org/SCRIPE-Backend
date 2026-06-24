using Core.Application.Caching;
namespace Compliance.Application.Commands.Retention;

public sealed record UpdateRetentionPolicyCommand(
    Guid TenantId,
    Guid PolicyId,
    int RetentionDays,
    string ExpiryAction,
    bool IsActive
) : ICommand, IInvalidatesCache
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["RetentionPolicy:"];
}
