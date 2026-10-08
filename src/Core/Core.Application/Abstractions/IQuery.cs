using AstraFlow.Mediator;

namespace Core.Application.Abstractions;

/// <summary>
/// SCRIPE semantic marker for read operations (queries that only read state).
/// Wraps <see cref="IRequest{TResponse}"/> directly with the response type â€”
/// queries return their result directly (not wrapped in Result) since reads
/// do not mutate state and failures surface as empty collections or null.
///
/// <para>
/// Usage:
/// <code>
/// public sealed record GetAdminByIdQuery(string Id) : IQuery&lt;AdminResponse?&gt;;
/// public sealed record GetAdminsQuery(int Page, int PageSize) : IQuery&lt;PagedResult&lt;AdminListResponse&gt;&gt;;
/// </code>
/// </para>
///
/// <para>
/// Queries that can fail (e.g., access control) may use <c>IQuery&lt;Result&lt;T&gt;&gt;</c>
/// or return <c>null</c> to indicate "not found".
/// </para>
/// </summary>
/// <typeparam name="TResponse">The query response type.</typeparam>
/// <summary>
/// Represents the IQuery type.
/// </summary>
public interface IQuery<out TResponse> : IRequest<TResponse>;
