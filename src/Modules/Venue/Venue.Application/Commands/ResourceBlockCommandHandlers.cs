using AstraFlow.Mediator;
using Core.Application.Common;
using Venue.Application.Services;

namespace Venue.Application.Commands;

/// <summary>Thin explicit command adapters; the shared service owns validation, scope, and CAS.</summary>
/// <summary>
/// Represents the ResourceBlockCommandHandlers type.
/// </summary>
public sealed class ResourceBlockCommandHandlers
    : IRequestHandler<CreateBlackoutCommand, Result<string>>,
        IRequestHandler<UpdateBlackoutCommand, Result>,
        IRequestHandler<DeleteBlackoutCommand, Result>,
        IRequestHandler<CreateMaintenanceBlockCommand, Result<string>>,
        IRequestHandler<UpdateMaintenanceBlockCommand, Result>,
        IRequestHandler<DeleteMaintenanceBlockCommand, Result>
{
    private readonly ResourceBlockAuthoringService _authoring;

    public ResourceBlockCommandHandlers(ResourceBlockAuthoringService authoring) =>
        _authoring = authoring;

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

    public Task<Result> Handle(UpdateBlackoutCommand request, CancellationToken ct) =>
        _authoring.UpdateBlackoutAsync(
            request.Id,
            request.TimeZoneId,
            request.StartLocal,
            request.EndLocal,
            request.HardBlock,
            request.Reason,
            request.ExpectedVersion,
            ct
        );

    public Task<Result> Handle(DeleteBlackoutCommand request, CancellationToken ct) =>
        _authoring.DeleteBlackoutAsync(request.Id, request.ExpectedVersion, ct);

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

    public Task<Result> Handle(UpdateMaintenanceBlockCommand request, CancellationToken ct) =>
        _authoring.UpdateMaintenanceBlockAsync(
            request.Id,
            request.TimeZoneId,
            request.StartLocal,
            request.EndLocal,
            request.HardBlock,
            request.Reason,
            request.ExpectedVersion,
            ct
        );

    public Task<Result> Handle(DeleteMaintenanceBlockCommand request, CancellationToken ct) =>
        _authoring.DeleteMaintenanceBlockAsync(request.Id, request.ExpectedVersion, ct);
}
