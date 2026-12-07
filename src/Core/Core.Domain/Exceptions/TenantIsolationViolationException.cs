namespace Core.Domain.Exceptions;

/// <summary>
/// Exception thrown when a persistence or domain operation attempts to create, modify, delete,
/// or re-parent an entity across tenant boundaries without an authorized elevation scope.
/// Inherits from <see cref="UnauthorizedAccessException"/> so the AstraFlow domain exception handler
/// maps it directly to <c>ErrorType.Forbidden</c> (HTTP 403 Forbidden).
/// </summary>
public sealed class TenantIsolationViolationException : UnauthorizedAccessException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TenantIsolationViolationException"/> class.
    /// </summary>
    /// <param name="message">Safe diagnostic message describing the tenant boundary violation.</param>
    /// <param name="entityName">CLR type name of the entity involved in the violation.</param>
    /// <param name="operation">Write operation that violated isolation (for example, <c>Insert</c>, <c>Update</c>, <c>Delete</c>, or <c>ReParent</c>).</param>
    /// <param name="actorTenantId">Effective tenant identifier of the calling actor, or <c>null</c> for platform/unauthenticated callers.</param>
    /// <param name="entityTenantId">Current tenant identifier on the entity being persisted.</param>
    /// <param name="originalEntityTenantId">Original persisted tenant identifier on updates/deletes, if applicable.</param>
    public TenantIsolationViolationException(
        string message,
        string entityName,
        string operation,
        Guid? actorTenantId = null,
        Guid? entityTenantId = null,
        Guid? originalEntityTenantId = null
    )
        : base(message)
    {
        EntityName = entityName;
        Operation = operation;
        ActorTenantId = actorTenantId;
        EntityTenantId = entityTenantId;
        OriginalEntityTenantId = originalEntityTenantId;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TenantIsolationViolationException"/> class with an inner exception.
    /// </summary>
    /// <param name="message">Safe diagnostic message describing the tenant boundary violation.</param>
    /// <param name="entityName">CLR type name of the entity involved in the violation.</param>
    /// <param name="operation">Write operation that violated isolation.</param>
    /// <param name="innerException">Underlying exception that caused this violation.</param>
    /// <param name="actorTenantId">Effective tenant identifier of the calling actor.</param>
    /// <param name="entityTenantId">Current tenant identifier on the entity being persisted.</param>
    /// <param name="originalEntityTenantId">Original persisted tenant identifier on updates/deletes, if applicable.</param>
    public TenantIsolationViolationException(
        string message,
        string entityName,
        string operation,
        Exception innerException,
        Guid? actorTenantId = null,
        Guid? entityTenantId = null,
        Guid? originalEntityTenantId = null
    )
        : base(message, innerException)
    {
        EntityName = entityName;
        Operation = operation;
        ActorTenantId = actorTenantId;
        EntityTenantId = entityTenantId;
        OriginalEntityTenantId = originalEntityTenantId;
    }

    /// <summary>
    /// Gets the CLR type name of the entity involved in the isolation violation.
    /// </summary>
    public string EntityName { get; }

    /// <summary>
    /// Gets the persistence operation that triggered the violation.
    /// </summary>
    public string Operation { get; }

    /// <summary>
    /// Gets the effective tenant identifier of the actor attempting the operation.
    /// </summary>
    public Guid? ActorTenantId { get; }

    /// <summary>
    /// Gets the current tenant identifier value present on the entity.
    /// </summary>
    public Guid? EntityTenantId { get; }

    /// <summary>
    /// Gets the original persisted tenant identifier on modified or deleted entities.
    /// </summary>
    public Guid? OriginalEntityTenantId { get; }
}
