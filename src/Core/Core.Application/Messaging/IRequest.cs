namespace Core.Application.Messaging;

/// <summary>
/// Marker interface for a NEXORA mediator request that returns a response.
/// </summary>
/// <typeparam name="TResponse">The response type produced by the matching request handler.</typeparam>
public interface IRequest<out TResponse>
{
}
