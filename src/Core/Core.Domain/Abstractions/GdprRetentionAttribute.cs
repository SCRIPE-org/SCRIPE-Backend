namespace Core.Domain.Abstractions;

/// <summary>
/// Declares GDPR / data-retention metadata on a domain entity so automated retention sweeps
/// and compliance jobs can enforce retention windows and PII anonymization.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
public sealed class GdprRetentionAttribute : Attribute
{
    public int Days { get; }
    public bool AnonymizePii { get; set; }

    public GdprRetentionAttribute(int days, bool anonymizePii = true)
    {
        Days = days;
        AnonymizePii = anonymizePii;
    }
}
