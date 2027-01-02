using System.Diagnostics.CodeAnalysis;

namespace Core.Application.Events;

/// <summary>
/// Resolves trusted outbox event CLR types strictly from allowlisted assemblies and event contracts
/// before JSON deserialization.
/// </summary>
public interface IOutboxEventTypeAllowlist
{
    /// <summary>
    /// Attempts to resolve <paramref name="assemblyQualifiedTypeName"/> to a concrete, non-generic
    /// <see cref="Core.Domain.Events.IDomainEvent"/> or <see cref="IIntegrationEvent"/> belonging to an
    /// allowlisted first-party assembly.
    /// </summary>
    bool TryResolveAllowedType(
        string? assemblyQualifiedTypeName,
        [NotNullWhen(true)] out Type? resolvedType
    );
}
