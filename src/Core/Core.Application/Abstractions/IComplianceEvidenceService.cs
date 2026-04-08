namespace Core.Application.Abstractions;

/// <summary>
/// Generates compliance evidence packages for external auditors.
/// One-click generation of structured ZIP archives.
///
/// Supported frameworks:
/// - SOC 2 Type II: access controls, change management, encryption, incident log, uptime
/// - ISO 27001: asset inventory, risk register, access review, policies, audit trail
/// - GDPR: DPA records, consent log, DSR log, data flow map, retention, anonymization proof
/// - HIPAA: access logs, encryption attestation, BAA records, security incidents
/// - PCI-DSS: network segmentation, encryption, access controls, vulnerability scans
/// </summary>
public interface IComplianceEvidenceService
{
    /// <summary>
    /// Generates a compliance evidence package for the specified framework.
    /// Returns a ZIP archive as a byte array.
    /// </summary>
    Task<ComplianceEvidencePackage> GeneratePackageAsync(
        ComplianceFramework framework,
        Guid tenantId,
        DateRange period,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets a list of available evidence sections for a framework.
    /// Used to let admins preview what's included before generating.
    /// </summary>
    IReadOnlyList<EvidenceSection> GetSections(ComplianceFramework framework);
}

/// <summary>
/// Compliance frameworks supported for evidence generation.
/// </summary>
public enum ComplianceFramework
{
    Soc2TypeII = 0,
    Iso27001 = 1,
    Gdpr = 2,
    Hipaa = 3,
    PciDss = 4,
    Sox = 5,
}

/// <summary>
/// A section of a compliance evidence package.
/// </summary>
public record EvidenceSection(
    string Name,
    string Description,
    string Category
);

/// <summary>
/// Generated compliance evidence package.
/// </summary>
public record ComplianceEvidencePackage(
    ComplianceFramework Framework,
    byte[] ZipArchive,
    string FileName,
    int SectionCount,
    DateTime GeneratedAt
);

/// <summary>
/// Date range for compliance evidence.
/// </summary>
public record DateRange(DateTime From, DateTime To);
