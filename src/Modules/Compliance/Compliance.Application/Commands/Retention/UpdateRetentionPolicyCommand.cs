using Core.Application.Caching;
namespace Compliance.Application.Commands.Retention;

/// <summary>
/// Command to update retention policy.
/// </summary>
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
