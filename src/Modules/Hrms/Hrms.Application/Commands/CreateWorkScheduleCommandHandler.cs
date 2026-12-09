using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed class CreateWorkScheduleCommandHandler
    : IRequestHandler<CreateWorkScheduleCommand, Result<string>>
{
    private readonly IWorkScheduleRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public CreateWorkScheduleCommandHandler(
        IWorkScheduleRepository repository,
        IIdEncryptionService idEncryption,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<string>> Handle(
        CreateWorkScheduleCommand request,
        CancellationToken ct
    )
    {
        var tenantResult = HrmsBranchScopeHelper.RequireTenantContext(_currentUser);
        if (tenantResult.IsFailure)
        {
            return tenantResult.Error;
        }
        var tenantId = tenantResult.Value;

        var scopeError = await HrmsBranchScopeHelper.EnsureTenantWideScopeAsync(
            _scopeResolver,
            _currentUser,
            ct,
            tenantId
        );
        if (scopeError is not null)
        {
            return scopeError;
        }

        var code = request.Code.Trim();
        var existing = await _repository.GetByCodeAsync(code, tenantId, ct);
        if (existing != null)
        {
            return Error.Validation(
                ErrorCodes.AlreadyExists,
                "A work schedule with this code already exists."
            );
        }

        var days = new List<WorkScheduleDay>();
        decimal weeklyHours = 0;

        foreach (var dayDto in request.Days)
        {
            TimeSpan? start = null;
            TimeSpan? end = null;
            decimal dayHours = 0;

            if (dayDto.IsWorkingDay)
            {
                if (
                    string.IsNullOrWhiteSpace(dayDto.StartTime)
                    || string.IsNullOrWhiteSpace(dayDto.EndTime)
                )
                {
                    return Error.Validation(
                        "InvalidWorkingDay",
                        $"Working day {(DayOfWeek)dayDto.DayOfWeek} must have start and end times."
                    );
                }

                if (
                    !TimeSpan.TryParse(dayDto.StartTime, out var parsedStart)
                    || !TimeSpan.TryParse(dayDto.EndTime, out var parsedEnd)
                )
                {
                    return Error.Validation(
                        "InvalidTimeFormat",
                        $"Invalid time format for day {(DayOfWeek)dayDto.DayOfWeek}. Expected HH:mm."
                    );
                }

                start = parsedStart;
                end = parsedEnd;

                int totalMins;
                if (end < start)
                {
                    totalMins =
                        (24 * 60 - (int)start.Value.TotalMinutes) + (int)end.Value.TotalMinutes;
                }
                else
                {
                    totalMins = (int)end.Value.TotalMinutes - (int)start.Value.TotalMinutes;
                }

                if (dayDto.BreakMinutes < 0)
                {
                    return Error.Validation(
                        "InvalidBreakMinutes",
                        "Break minutes cannot be negative."
                    );
                }

                if (dayDto.BreakMinutes >= totalMins)
                {
                    return Error.Validation(
                        "BreakExceedsWorkTime",
                        $"Break duration ({dayDto.BreakMinutes}m) cannot meet or exceed working interval ({totalMins}m)."
                    );
                }

                var netMins = totalMins - dayDto.BreakMinutes;
                dayHours = Math.Round((decimal)netMins / 60m, 2);
                weeklyHours += dayHours;
            }

            days.Add(
                new WorkScheduleDay
                {
                    TenantId = tenantId,
                    DayOfWeek = (DayOfWeek)dayDto.DayOfWeek,
                    IsWorkingDay = dayDto.IsWorkingDay,
                    StartTime = start,
                    EndTime = end,
                    BreakMinutes = dayDto.IsWorkingDay ? dayDto.BreakMinutes : 0,
                    ExpectedHours = dayHours,
                }
            );
        }

        var entity = new WorkSchedule
        {
            TenantId = tenantId,
            Code = code,
            Name = request.Name.Trim(),
            Description = request.Description?.Trim(),
            IsActive = true,
            WeeklyHours = weeklyHours,
            GraceLateMinutes = request.GraceLateMinutes,
            GraceEarlyDepartureMinutes = request.GraceEarlyDepartureMinutes,
            Days = days,
        };

        await _repository.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(entity.Id);
    }
}
