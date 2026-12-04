using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed class CreateShiftTemplateCommandHandler
    : IRequestHandler<CreateShiftTemplateCommand, Result<string>>
{
    private readonly IShiftTemplateRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public CreateShiftTemplateCommandHandler(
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

    public async Task<Result<string>> Handle(
        CreateShiftTemplateCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var code = request.Code.Trim();
        var existing = await _repository.GetByCodeAsync(code, tenantId.Value, ct);
        if (existing != null)
        {
            return Error.Validation(
                ErrorCodes.AlreadyExists,
                "A shift template with this code already exists."
            );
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

        var entity = new ShiftTemplate
        {
            TenantId = tenantId.Value,
            Code = code,
            Name = request.Name.Trim(),
            Description = request.Description?.Trim(),
            StartTime = startTime,
            EndTime = endTime,
            IsOvernight = isOvernight,
            BreakMinutes = request.BreakMinutes,
            DurationHours = durationHours,
            GraceLateMinutes = request.GraceLateMinutes,
            GraceEarlyDepartureMinutes = request.GraceEarlyDepartureMinutes,
            IsActive = true,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
