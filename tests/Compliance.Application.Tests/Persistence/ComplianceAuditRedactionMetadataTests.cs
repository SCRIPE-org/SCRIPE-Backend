using Compliance.Domain.Entities;
using Core.Domain.Abstractions;

namespace Compliance.Application.Tests.Persistence;

public sealed class ComplianceAuditRedactionMetadataTests
{
    [Fact]
    public void Subject_identifiers_free_text_and_export_payloads_are_redacted_from_audit_payloads()
    {
        AssertRedacted<ConsentRecord>(nameof(ConsentRecord.IpAddress));
        AssertRedacted<ConsentRecord>(nameof(ConsentRecord.UserAgent));
        AssertRedacted<DataSubjectRequest>(nameof(DataSubjectRequest.SubjectEmail));
        AssertRedacted<DataSubjectRequest>(nameof(DataSubjectRequest.Resolution));
        AssertRedacted<DataSubjectRequest>(nameof(DataSubjectRequest.ExportFileUrl));
        AssertRedacted<DataSubjectRequest>(nameof(DataSubjectRequest.ExportDataJson));
        AssertRedacted<DataSubjectRequest>(nameof(DataSubjectRequest.RequesterNotes));
        AssertRedacted<DsrStatusHistory>(nameof(DsrStatusHistory.Notes));
        AssertRedacted<ComplianceReport>(nameof(ComplianceReport.FileUrl));
        AssertRedacted<ComplianceReport>(nameof(ComplianceReport.ErrorMessage));
        AssertRedacted<DsrModuleExecution>(nameof(DsrModuleExecution.ErrorMessage));
        AssertRedacted<RetentionExecution>(nameof(RetentionExecution.ErrorMessage));
    }

    private static void AssertRedacted<T>(string propertyName)
    {
        var property = typeof(T).GetProperty(propertyName);
        Assert.NotNull(property);
        Assert.True(
            property!.IsDefined(typeof(AuditRedactedAttribute), true),
            $"{typeof(T).Name}.{propertyName}"
        );
    }
}
