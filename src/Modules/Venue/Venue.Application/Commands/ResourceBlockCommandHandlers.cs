using AstraFlow.Mediator;
using Core.Application.Common;
using Venue.Application.Services;

namespace Venue.Application.Commands;

/// <summary>Thin explicit command adapters delegating validation, scope, and CAS to <see cref="ResourceBlockAuthoringService"/>.</summary>
public sealed class ResourceBlockCommandHandlers
    : IRequestHandler<CreateBlackoutCommand, Result<string>>,
        IRequestHandler<UpdateBlackoutCommand, Result>,
        IRequestHandler<DeleteBlackoutCommand, Result>,
        IRequestHandler<CreateMaintenanceBlockCommand, Result<string>>,
        IRequestHandler<UpdateMaintenanceBlockCommand, Result>,
        IRequestHandler<DeleteMaintenanceBlockCommand, Result>
{
    private readonly ResourceBlockAuthoringService _authoring;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResourceBlockCommandHandlers"/> class.
    /// </summary>
    public ResourceBlockCommandHandlers(ResourceBlockAuthoringService authoring) =>
        _authoring = authoring;

    /// <summary>Handles <see cref="CreateBlackoutCommand"/>.</summary>
    public Task<Result<string>> Handle(CreateBlackoutCommand request, CancellationToken ct) =>
        _authoring.CreateBlackoutAsync(
            request.ResourceId,
            request.TimeZoneId,
            request.StartLocal,
            request.EndLocal,
            request.HardBlock,
            request.Reason,
            ct
        );

    /// <summary>Handles <see cref="UpdateBlackoutCommand"/>.</summary>
    public Task<Result> Handle(UpdateBlackoutCommand request, CancellationToken ct) =>
        _authoring.UpdateBlackoutAsync(
            request.Id,
            request.TimeZoneId,
            request.StartLocal,
            request.EndLocal,
            request.HardBlock,
            request.Reason,
            request.ExpectedVersion,
            request.RowVersion,
            ct
        );

    /// <summary>Handles <see cref="DeleteBlackoutCommand"/>.</summary>
    public Task<Result> Handle(DeleteBlackoutCommand request, CancellationToken ct) =>
        _authoring.DeleteBlackoutAsync(request.Id, request.ExpectedVersion, request.RowVersion, ct);

    /// <summary>Handles <see cref="CreateMaintenanceBlockCommand"/>.</summary>
    public Task<Result<string>> Handle(
        CreateMaintenanceBlockCommand request,
        CancellationToken ct
    ) =>
        _authoring.CreateMaintenanceBlockAsync(
            request.ResourceId,
            request.TimeZoneId,
            request.StartLocal,
            request.EndLocal,
            request.HardBlock,
            request.Reason,
            ct
        );

    /// <summary>Handles <see cref="UpdateMaintenanceBlockCommand"/>.</summary>
    public Task<Result> Handle(UpdateMaintenanceBlockCommand request, CancellationToken ct) =>
        _authoring.UpdateMaintenanceBlockAsync(
            request.Id,
            request.TimeZoneId,
            request.StartLocal,
            request.EndLocal,
            request.HardBlock,
            request.Reason,
            request.ExpectedVersion,
            request.RowVersion,
            ct
        );

    /// <summary>Handles <see cref="DeleteMaintenanceBlockCommand"/>.</summary>
    public Task<Result> Handle(DeleteMaintenanceBlockCommand request, CancellationToken ct) =>
        _authoring.DeleteMaintenanceBlockAsync(
            request.Id,
            request.ExpectedVersion,
            request.RowVersion,
            ct
        );
}
