using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Analytics.Application.Commands.Events;

/// <summary>
/// Handler for TrackEventCommand.
/// </summary>
public sealed class TrackEventCommandHandler : IRequestHandler<TrackEventCommand, Result<bool>>
{
    /// <summary>
    /// Handles the command.
    /// </summary>
    public Task<Result<bool>> Handle(TrackEventCommand request, CancellationToken cancellationToken)
    {
        // Simple mock implementation for now
        return Task.FromResult(Result<bool>.Success(true));
    }
}
