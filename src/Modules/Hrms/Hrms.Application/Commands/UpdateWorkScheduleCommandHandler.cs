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

public sealed class UpdateWorkScheduleCommandHandler
    : IRequestHandler<UpdateWorkScheduleCommand, Result>
{
    private readonly IWorkScheduleRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public UpdateWorkScheduleCommandHandler(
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

    public async Task<Result> Handle(UpdateWorkScheduleCommand request, CancellationToken ct)
    {
        var tenantResult = HrmsBranchScopeHelper.RequireTenantContext(_currentUser);
        if (tenantResult.IsFailure)
        {
            return tenantResult.Error;
        }
        var tenantId = tenantResult.Value;

        var scheduleId = _idEncryption.TryDecrypt(request.Id);
        if (!scheduleId.HasValue || scheduleId.Value == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Work schedule not found.");
        }

        var schedule = await _repository.GetByIdWithDaysAsync(scheduleId.Value, ct);
        if (schedule == null || schedule.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Work schedule not found.");
        }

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

        schedule.Name = request.Name.Trim();
        schedule.Description = request.Description?.Trim();
        schedule.IsActive = request.IsActive;
        schedule.GraceLateMinutes = request.GraceLateMinutes;
        schedule.GraceEarlyDepartureMinutes = request.GraceEarlyDepartureMinutes;

        decimal weeklyHours = 0;
        var existingByDay = schedule.Days.ToDictionary(d => d.DayOfWeek);
        var incomingDays = new HashSet<DayOfWeek>();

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

            var dow = (DayOfWeek)dayDto.DayOfWeek;
            incomingDays.Add(dow);
            if (existingByDay.TryGetValue(dow, out var existingDay))
            {
                existingDay.IsWorkingDay = dayDto.IsWorkingDay;
                existingDay.StartTime = start;
                existingDay.EndTime = end;
                existingDay.BreakMinutes = dayDto.IsWorkingDay ? dayDto.BreakMinutes : 0;
                existingDay.ExpectedHours = dayHours;
            }
            else
            {
                schedule.Days.Add(
                    new WorkScheduleDay
                    {
                        TenantId = tenantId,
                        WorkScheduleId = schedule.Id,
                        DayOfWeek = dow,
                        IsWorkingDay = dayDto.IsWorkingDay,
                        StartTime = start,
                        EndTime = end,
                        BreakMinutes = dayDto.IsWorkingDay ? dayDto.BreakMinutes : 0,
                        ExpectedHours = dayHours,
                    }
                );
            }
        }

        foreach (var staleDay in schedule.Days.Where(d => !incomingDays.Contains(d.DayOfWeek)).ToList())
        {
            schedule.Days.Remove(staleDay);
        }

        schedule.WeeklyHours = weeklyHours;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
