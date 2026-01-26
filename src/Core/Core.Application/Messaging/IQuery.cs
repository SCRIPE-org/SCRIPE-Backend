using Core.Application.Common;
using MediatR;

namespace Core.Application.Messaging;

/// <summary>
/// Marker interface for queries (read operations).
/// Queries should not change state, only return data.
/// </summary>
public interface IQuery<TResponse> : IRequest<Result<TResponse>>
{
}
