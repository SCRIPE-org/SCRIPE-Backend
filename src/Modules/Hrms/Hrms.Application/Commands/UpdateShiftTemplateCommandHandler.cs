using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed class UpdateShiftTemplateCommandHandler
    : IRequestHandler<UpdateShiftTemplateCommand, Result>
{
    private readonly IShiftTemplateRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public UpdateShiftTemplateCommandHandler(
        IShiftTemplateRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(UpdateShiftTemplateCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var shiftId = _idEncryption.TryDecrypt(request.Id);
        if (!shiftId.HasValue || shiftId.Value == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Shift template not found.");
        }

        var template = await _repository.GetByIdAsync(shiftId.Value, ct);
        if (template == null || template.TenantId != tenantId.Value)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Shift template not found.");
        }

        if (
            !TimeSpan.TryParse(request.StartTime, out var startTime)
            || !TimeSpan.TryParse(request.EndTime, out var endTime)
        )
        {
            return Error.Validation(
                "InvalidTimeFormat",
                "Invalid start or end time format. Expected HH:mm."
            );
        }

        var isOvernight = endTime < startTime;
        int totalMinutes;
        if (isOvernight)
        {
            totalMinutes = (24 * 60 - (int)startTime.TotalMinutes) + (int)endTime.TotalMinutes;
        }
        else
        {
            totalMinutes = (int)endTime.TotalMinutes - (int)startTime.TotalMinutes;
        }

        if (totalMinutes <= 0)
        {
            return Error.Validation("InvalidDuration", "Shift duration must be greater than zero.");
        }

        if (request.BreakMinutes < 0)
        {
            return Error.Validation("InvalidBreakMinutes", "Break minutes cannot be negative.");
        }

        if (request.BreakMinutes >= totalMinutes)
        {
            return Error.Validation(
                "BreakExceedsShift",
                $"Break duration ({request.BreakMinutes}m) cannot meet or exceed shift duration ({totalMinutes}m)."
            );
        }

        var netMinutes = totalMinutes - request.BreakMinutes;
        var durationHours = Math.Round((decimal)netMinutes / 60m, 2);

        template.Name = request.Name.Trim();
        template.Description = request.Description?.Trim();
        template.StartTime = startTime;
        template.EndTime = endTime;
        template.IsOvernight = isOvernight;
        template.BreakMinutes = request.BreakMinutes;
        template.DurationHours = durationHours;
        template.GraceLateMinutes = request.GraceLateMinutes;
        template.GraceEarlyDepartureMinutes = request.GraceEarlyDepartureMinutes;
        template.IsActive = request.IsActive;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
