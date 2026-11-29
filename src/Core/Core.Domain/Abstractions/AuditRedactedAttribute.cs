namespace Core.Domain.Abstractions;

/// <summary>
/// Marks a persisted property whose value must be omitted from entity-change audit payloads.
/// The business value remains available to authorized application reads and writes.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class AuditRedactedAttribute : Attribute { }
