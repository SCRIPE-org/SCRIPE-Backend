using Core.Domain.Abstractions;
using DataTransfer.Domain.Entities;

namespace DataTransfer.Application.Tests.Persistence;

public sealed class DataTransferAuditRedactionMetadataTests
{
    [Fact]
    public void Job_actor_snapshot_is_marked_for_audit_redaction()
    {
        var property = typeof(DataTransferJob).GetProperty(
            nameof(DataTransferJob.ActorSnapshotJson)
        );
        Assert.NotNull(property);
        Assert.True(
            property!.IsDefined(typeof(AuditRedactedAttribute), inherit: true),
            "DataTransferJob.ActorSnapshotJson must carry [AuditRedacted]."
        );
    }
}
