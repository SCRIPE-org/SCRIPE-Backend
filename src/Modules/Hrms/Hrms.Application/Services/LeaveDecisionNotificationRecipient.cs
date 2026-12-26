using Core.Application.Abstractions;
using Core.Application.Common;
using Microsoft.Extensions.Logging;

namespace Hrms.Application.Services;

internal static class LeaveDecisionNotificationRecipient
{
    internal static async Task<Guid?> ResolveAsync(
        IStaffReader staffReader,
        Guid tenantId,
        Guid staffId,
        ILogger? logger,
        CancellationToken ct
    )
    {
        Result<StaffSummary> recipient;
        try
        {
            recipient = await staffReader.GetByIdAsync(tenantId, staffId, ct);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            ct.ThrowIfCancellationRequested();
            logger?.LogWarning(
                "Leave decision notification skipped because recipient lookup failed."
            );
            return null;
        }

        return
            recipient.IsSuccess
            && recipient.Value is { IsActive: true, IdentityUserId: Guid userId } summary
            && summary.StaffId == staffId
            && summary.TenantId == tenantId
            && userId != Guid.Empty
            ? userId
            : null;
    }
}
