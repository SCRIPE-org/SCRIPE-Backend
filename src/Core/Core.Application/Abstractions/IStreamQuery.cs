using AstraFlow.Mediator;

namespace Core.Application.Abstractions;

/// <summary>
/// SCRIPE-specific marker interface for stream queries.
/// Extends AstraFlow's <see cref="IStreamRequest{TResponse}"/> with the
/// SCRIPE naming convention and constraint pattern.
///
/// <para>
/// Use for high-volume read operations where results should be streamed
/// to the caller rather than collected into a list first â€” e.g. audit log
/// exports, bulk entity streaming for ETL pipelines, real-time dashboard feeds.
/// </para>
///
/// <para>Usage:</para>
/// <code>
/// public sealed record StreamAuditLogsQuery(Guid TenantId, DateTimeOffset From, DateTimeOffset To)
///     : IStreamQuery&lt;AuditLogEntry&gt;;
///
/// public sealed class StreamAuditLogsQueryHandler
///     : IStreamRequestHandler&lt;StreamAuditLogsQuery, AuditLogEntry&gt;
/// {
///     public async IAsyncEnumerable&lt;AuditLogEntry&gt; Handle(
///         StreamAuditLogsQuery request, [EnumeratorCancellation] CancellationToken ct)
///     {
///         await foreach (var entry in _repository.StreamAsync(request.TenantId, ct))
///             yield return entry;
///     }
/// }
/// </code>
/// </summary>
/// <typeparam name="TResponse">The type of each streamed item.</typeparam>
/// <summary>
/// Represents the IStreamQuery type.
/// </summary>
public interface IStreamQuery<out TResponse> : IStreamRequest<TResponse>;
