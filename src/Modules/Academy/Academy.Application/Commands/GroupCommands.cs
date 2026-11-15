using System.Text.Json;
using Academy.Application.Services;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Academy.Application.Abstractions;
using Academy.Application.Contracts;
using Academy.Application.DTOs;
using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Domain.Policies;

namespace Academy.Application.Commands;

// ==========================================
// 1. Create Training Group
// ==========================================
public sealed record CreateTrainingGroupCommand(
    Guid OfferingId,
    string NameEn,
    string NameAr,
    string? Code,
    int MaxCapacity,
    int MinCapacity = 1,
    string? ScheduleDescriptionEn = null,
    string? ScheduleDescriptionAr = null,
    IReadOnlyList<int>? ScheduleDaysOfWeek = null,
    string? ScheduleStartTime = null,
    string? ScheduleEndTime = null,
    string? ScheduleTimeZoneId = null
) : IRequest<Result<TrainingGroupDto>>;

public sealed class CreateTrainingGroupCommandHandler : IRequestHandler<CreateTrainingGroupCommand, Result<TrainingGroupDto>>
{
    private readonly IAcademyRepository<TrainingGroup> _groupRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IBranchOperationsReader? _branchReader;

    public CreateTrainingGroupCommandHandler(
        IAcademyRepository<TrainingGroup> groupRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IBranchOperationsReader? branchReader = null)
    {
        _groupRepository = groupRepository;
        _offeringRepository = offeringRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _branchReader = branchReader;
    }

    public async Task<Result<TrainingGroupDto>> Handle(CreateTrainingGroupCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
            return Result.Failure<TrainingGroupDto>(Error.Unauthorized("A valid tenant context is required."));

        var tenantId = _currentUser.TenantId.Value;

        var offering = await _offeringRepository.GetByIdAsync(request.OfferingId, ct);
        if (offering == null || offering.TenantId != tenantId)
            return Result.Failure<TrainingGroupDto>(Error.NotFound("Program offering not found."));

        if (!MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, offering.BranchId))
            return Result.Failure<TrainingGroupDto>(Error.Forbidden("You do not have authorization to manage groups for this branch."));

        if (request.MaxCapacity < 1)
            return Result.Failure<TrainingGroupDto>(Error.Validation("MaxCapacity must be at least 1."));

        if (request.MinCapacity < 1 || request.MinCapacity > request.MaxCapacity)
            return Result.Failure<TrainingGroupDto>(Error.Validation("MinCapacity must be between 1 and MaxCapacity."));

        string? daysOfWeekStr = null;
        string? startTime = request.ScheduleStartTime?.Trim();
        string? endTime = request.ScheduleEndTime?.Trim();
        string? timeZoneId = request.ScheduleTimeZoneId?.Trim();
        string? descEn = request.ScheduleDescriptionEn?.Trim();
        string? descAr = request.ScheduleDescriptionAr?.Trim();

        if (request.ScheduleDaysOfWeek != null && request.ScheduleDaysOfWeek.Count > 0)
        {
            if (request.ScheduleDaysOfWeek.Any(d => d < 0 || d > 6))
                return Result.Failure<TrainingGroupDto>(Error.Validation("ScheduleDaysOfWeek", "Days of week must be between 0 (Sunday) and 6 (Saturday)."));

            var distinctSortedDays = request.ScheduleDaysOfWeek.Distinct().OrderBy(d => d).ToList();
            daysOfWeekStr = string.Join(",", distinctSortedDays);
        }

        if (!string.IsNullOrEmpty(startTime) || !string.IsNullOrEmpty(endTime))
        {
            if (string.IsNullOrEmpty(startTime) || string.IsNullOrEmpty(endTime))
                return Result.Failure<TrainingGroupDto>(Error.Validation("ScheduleTime", "Both start time and end time are required."));

            if (!WeeklyScheduleFormatter.IsValidTimeRange(startTime, endTime, out var timeErr))
                return Result.Failure<TrainingGroupDto>(Error.Validation("ScheduleTime", timeErr!));
        }

        if (!string.IsNullOrEmpty(daysOfWeekStr) && !string.IsNullOrEmpty(startTime) && !string.IsNullOrEmpty(endTime))
        {
            if (string.IsNullOrEmpty(timeZoneId))
            {
                if (_branchReader != null && offering.BranchId != Guid.Empty)
                {
                    try
                    {
                        var branchRes = await _branchReader.GetActiveByIdAsync(tenantId, offering.BranchId, ct);
                        if (branchRes.IsSuccess && !string.IsNullOrWhiteSpace(branchRes.Value?.TimeZoneId))
                        {
                            timeZoneId = branchRes.Value.TimeZoneId;
                        }
                    }
                    catch
                    {
                        // Fallback
                    }
                }
                if (string.IsNullOrEmpty(timeZoneId))
                {
                    timeZoneId = "Asia/Riyadh";
                }
            }

            var daysList = daysOfWeekStr.Split(',').Select(int.Parse).ToList();
            descEn = WeeklyScheduleFormatter.FormatEn(daysList, startTime, endTime, timeZoneId);
            descAr = WeeklyScheduleFormatter.FormatAr(daysList, startTime, endTime, timeZoneId);
        }

        var group = new TrainingGroup
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OfferingId = request.OfferingId,
            NameEn = request.NameEn.Trim(),
            NameAr = request.NameAr.Trim(),
            Code = request.Code?.Trim(),
            MinCapacity = request.MinCapacity,
            MaxCapacity = request.MaxCapacity,
            ActiveMemberCount = 0,
            Status = TrainingGroupStatus.Active,
            ScheduleDescriptionEn = descEn,
            ScheduleDescriptionAr = descAr,
            ScheduleDaysOfWeek = daysOfWeekStr,
            ScheduleStartTime = startTime,
            ScheduleEndTime = endTime,
            ScheduleTimeZoneId = timeZoneId
        };

        await _groupRepository.AddAsync(group, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        IReadOnlyList<int>? scheduleDays = null;
        if (!string.IsNullOrEmpty(group.ScheduleDaysOfWeek))
        {
            scheduleDays = group.ScheduleDaysOfWeek
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(int.Parse)
                .ToList();
        }

        return new TrainingGroupDto(
            group.Id,
            group.OfferingId,
            offering.NameEn,
            offering.NameAr,
            offering.BranchId,
            group.NameEn,
            group.NameAr,
            group.Code,
            group.MinCapacity,
            group.MaxCapacity,
            group.ActiveMemberCount,
            group.Status.ToString(),
            group.ScheduleDescriptionEn,
            group.ScheduleDescriptionAr,
            null,
            scheduleDays,
            group.ScheduleStartTime,
            group.ScheduleEndTime,
            group.ScheduleTimeZoneId
        );
    }
}

// ==========================================
// 2. Update Training Group
// ==========================================
public sealed record UpdateTrainingGroupCommand(
    Guid Id,
    string NameEn,
    string NameAr,
    string? Code,
    int MinCapacity,
    int MaxCapacity,
    TrainingGroupStatus Status,
    string? ScheduleDescriptionEn = null,
    string? ScheduleDescriptionAr = null,
    IReadOnlyList<int>? ScheduleDaysOfWeek = null,
    string? ScheduleStartTime = null,
    string? ScheduleEndTime = null,
    string? ScheduleTimeZoneId = null
) : IRequest<Result<TrainingGroupDto>>;

public sealed class UpdateTrainingGroupCommandHandler : IRequestHandler<UpdateTrainingGroupCommand, Result<TrainingGroupDto>>
{
    private readonly IAcademyRepository<TrainingGroup> _groupRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IBranchOperationsReader? _branchReader;

    public UpdateTrainingGroupCommandHandler(
        IAcademyRepository<TrainingGroup> groupRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IBranchOperationsReader? branchReader = null)
    {
        _groupRepository = groupRepository;
        _offeringRepository = offeringRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _branchReader = branchReader;
    }

    public async Task<Result<TrainingGroupDto>> Handle(UpdateTrainingGroupCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
            return Result.Failure<TrainingGroupDto>(Error.Unauthorized("A valid tenant context is required."));

        var tenantId = _currentUser.TenantId.Value;

        var group = await _groupRepository.GetByIdAsync(request.Id, ct);
        if (group == null || group.TenantId != tenantId)
            return Result.Failure<TrainingGroupDto>(Error.NotFound("Training group not found."));

        var offering = await _offeringRepository.GetByIdAsync(group.OfferingId, ct);
        if (offering == null || !MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, offering.BranchId))
            return Result.Failure<TrainingGroupDto>(Error.Forbidden("You do not have authorization to manage groups for this branch."));

        if (request.MaxCapacity < group.ActiveMemberCount)
            return Result.Failure<TrainingGroupDto>(Error.Validation($"Cannot reduce MaxCapacity below current active members ({group.ActiveMemberCount})."));

        if (request.MinCapacity < 1 || request.MinCapacity > request.MaxCapacity)
            return Result.Failure<TrainingGroupDto>(Error.Validation("MinCapacity must be between 1 and MaxCapacity."));

        string? daysOfWeekStr = group.ScheduleDaysOfWeek;
        string? startTime = request.ScheduleStartTime != null ? request.ScheduleStartTime.Trim() : group.ScheduleStartTime;
        string? endTime = request.ScheduleEndTime != null ? request.ScheduleEndTime.Trim() : group.ScheduleEndTime;
        string? timeZoneId = request.ScheduleTimeZoneId != null ? request.ScheduleTimeZoneId.Trim() : group.ScheduleTimeZoneId;
        string? descEn = request.ScheduleDescriptionEn?.Trim();
        string? descAr = request.ScheduleDescriptionAr?.Trim();

        if (request.ScheduleDaysOfWeek != null)
        {
            if (request.ScheduleDaysOfWeek.Count > 0)
            {
                if (request.ScheduleDaysOfWeek.Any(d => d < 0 || d > 6))
                    return Result.Failure<TrainingGroupDto>(Error.Validation("ScheduleDaysOfWeek", "Days of week must be between 0 (Sunday) and 6 (Saturday)."));

                var distinctSortedDays = request.ScheduleDaysOfWeek.Distinct().OrderBy(d => d).ToList();
                daysOfWeekStr = string.Join(",", distinctSortedDays);
            }
            else
            {
                daysOfWeekStr = null;
            }
        }

        if (request.ScheduleStartTime != null || request.ScheduleEndTime != null)
        {
            if (!string.IsNullOrEmpty(startTime) || !string.IsNullOrEmpty(endTime))
            {
                if (string.IsNullOrEmpty(startTime) || string.IsNullOrEmpty(endTime))
                    return Result.Failure<TrainingGroupDto>(Error.Validation("ScheduleTime", "Both start time and end time are required."));

                if (!WeeklyScheduleFormatter.IsValidTimeRange(startTime, endTime, out var timeErr))
                    return Result.Failure<TrainingGroupDto>(Error.Validation("ScheduleTime", timeErr!));
            }
        }

        if (!string.IsNullOrEmpty(daysOfWeekStr) && !string.IsNullOrEmpty(startTime) && !string.IsNullOrEmpty(endTime))
        {
            if (string.IsNullOrEmpty(timeZoneId))
            {
                if (_branchReader != null && offering.BranchId != Guid.Empty)
                {
                    try
                    {
                        var branchRes = await _branchReader.GetActiveByIdAsync(tenantId, offering.BranchId, ct);
                        if (branchRes.IsSuccess && !string.IsNullOrWhiteSpace(branchRes.Value?.TimeZoneId))
                        {
                            timeZoneId = branchRes.Value.TimeZoneId;
                        }
                    }
                    catch
                    {
                        // Fallback
                    }
                }
                if (string.IsNullOrEmpty(timeZoneId))
                {
                    timeZoneId = "Asia/Riyadh";
                }
            }

            var daysList = daysOfWeekStr.Split(',').Select(int.Parse).ToList();
            descEn = WeeklyScheduleFormatter.FormatEn(daysList, startTime, endTime, timeZoneId);
            descAr = WeeklyScheduleFormatter.FormatAr(daysList, startTime, endTime, timeZoneId);
        }
        else if (descEn == null && descAr == null)
        {
            descEn = group.ScheduleDescriptionEn;
            descAr = group.ScheduleDescriptionAr;
        }

        group.NameEn = request.NameEn.Trim();
        group.NameAr = request.NameAr.Trim();
        group.Code = request.Code?.Trim();
        group.MinCapacity = request.MinCapacity;
        group.MaxCapacity = request.MaxCapacity;
        group.Status = request.Status;
        group.ScheduleDescriptionEn = descEn;
        group.ScheduleDescriptionAr = descAr;
        group.ScheduleDaysOfWeek = daysOfWeekStr;
        group.ScheduleStartTime = startTime;
        group.ScheduleEndTime = endTime;
        group.ScheduleTimeZoneId = timeZoneId;

        _groupRepository.Update(group);
        await _unitOfWork.SaveChangesAsync(ct);

        IReadOnlyList<int>? scheduleDays = null;
        if (!string.IsNullOrEmpty(group.ScheduleDaysOfWeek))
        {
            scheduleDays = group.ScheduleDaysOfWeek
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(int.Parse)
                .ToList();
        }

        return new TrainingGroupDto(
            group.Id,
            group.OfferingId,
            offering.NameEn,
            offering.NameAr,
            offering.BranchId,
            group.NameEn,
            group.NameAr,
            group.Code,
            group.MinCapacity,
            group.MaxCapacity,
            group.ActiveMemberCount,
            group.Status.ToString(),
            group.ScheduleDescriptionEn,
            group.ScheduleDescriptionAr,
            null,
            scheduleDays,
            group.ScheduleStartTime,
            group.ScheduleEndTime,
            group.ScheduleTimeZoneId
        );
    }
}

// 3. Archive Training Group
// ==========================================
public sealed record ArchiveTrainingGroupCommand(Guid Id) : IRequest<Result>;

public sealed class ArchiveTrainingGroupCommandHandler : IRequestHandler<ArchiveTrainingGroupCommand, Result>
{
    private readonly IAcademyRepository<TrainingGroup> _groupRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public ArchiveTrainingGroupCommandHandler(
        IAcademyRepository<TrainingGroup> groupRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _groupRepository = groupRepository;
        _offeringRepository = offeringRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(ArchiveTrainingGroupCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
            return Result.Failure(Error.Unauthorized("A valid tenant context is required."));

        var tenantId = _currentUser.TenantId.Value;

        var group = await _groupRepository.GetByIdAsync(request.Id, ct);
        if (group == null || group.TenantId != tenantId)
            return Result.Failure(Error.NotFound("Training group not found."));

        var offering = await _offeringRepository.GetByIdAsync(group.OfferingId, ct);
        if (offering == null || !MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, offering.BranchId))
            return Result.Failure(Error.Forbidden("You do not have authorization to manage groups for this branch."));

        if (group.ActiveMemberCount > 0)
            return Result.Failure(Error.Validation($"Cannot archive group with {group.ActiveMemberCount} active athletes. Transfer or remove them first."));

        group.Status = TrainingGroupStatus.Archived;
        _groupRepository.Update(group);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

// ==========================================
// 4. Assign Athlete to Group
// ==========================================
public sealed record AssignAthleteToGroupCommand(
    Guid GroupId,
    Guid EnrollmentId,
    DateOnly? StartDate = null,
    string? AgeOverrideJustification = null
) : IRequest<Result<GroupMembershipDto>>;

public sealed class AssignAthleteToGroupCommandHandler : IRequestHandler<AssignAthleteToGroupCommand, Result<GroupMembershipDto>>
{
    private readonly IAcademyRepository<TrainingGroup> _groupRepository;
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<GroupMembership> _membershipRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<AcademyProgram>? _programRepository;
    private readonly IAcademyRepository<AcademySeason>? _seasonRepository;
    private readonly IAuditService? _auditService;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public AssignAthleteToGroupCommandHandler(
        IAcademyRepository<TrainingGroup> groupRepository,
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<GroupMembership> membershipRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IAcademyRepository<AcademyProgram>? programRepository = null,
        IAcademyRepository<AcademySeason>? seasonRepository = null,
        IAuditService? auditService = null)
    {
        _groupRepository = groupRepository;
        _enrollmentRepository = enrollmentRepository;
        _athleteRepository = athleteRepository;
        _membershipRepository = membershipRepository;
        _offeringRepository = offeringRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _programRepository = programRepository;
        _seasonRepository = seasonRepository;
        _auditService = auditService;
    }

    public async Task<Result<GroupMembershipDto>> Handle(AssignAthleteToGroupCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
            return Result.Failure<GroupMembershipDto>(Error.Unauthorized("A valid tenant context is required."));

        var tenantId = _currentUser.TenantId.Value;

        var group = await _groupRepository.GetByIdAsync(request.GroupId, ct);
        if (group == null || group.TenantId != tenantId)
            return Result.Failure<GroupMembershipDto>(Error.NotFound("Training group not found."));

        var offering = await _offeringRepository.GetByIdAsync(group.OfferingId, ct);
        if (offering == null || !MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, offering.BranchId))
            return Result.Failure<GroupMembershipDto>(Error.Forbidden("You do not have authorization to manage groups for this branch."));

        if (group.Status != TrainingGroupStatus.Active)
            return Result.Failure<GroupMembershipDto>(Error.Validation("Cannot assign athletes to an inactive or archived training group."));

        if (GroupCapacityPolicy.IsFull(group.ActiveMemberCount, group.MaxCapacity))
            return Result.Failure<GroupMembershipDto>(Error.Conflict("CapacityExceeded", $"Training group has reached maximum capacity ({group.MaxCapacity}). Please join the waitlist."));

        var enrollment = await _enrollmentRepository.GetByIdAsync(request.EnrollmentId, ct);
        if (enrollment == null || enrollment.TenantId != tenantId)
            return Result.Failure<GroupMembershipDto>(Error.NotFound("Enrollment not found."));

        if (enrollment.OfferingId != group.OfferingId)
            return Result.Failure<GroupMembershipDto>(Error.Validation("Enrollment does not belong to the same program offering as the training group."));

        var athlete = await _athleteRepository.GetByIdAsync(enrollment.AthleteId, ct);
        if (athlete == null || athlete.TenantId != tenantId)
            return Result.Failure<GroupMembershipDto>(Error.NotFound("Athlete not found."));

        // Authoritative Age Eligibility & Season Anchor Check (DEF-003)
        if (_programRepository != null && _seasonRepository != null)
        {
            var program = await _programRepository.GetByIdAsync(offering.ProgramId, ct);
            var season = await _seasonRepository.GetByIdAsync(offering.SeasonId, ct);

            if (program != null && season != null)
            {
                var seasonRefYear = AcademyAgePolicy.SeasonReferenceYear(season.StartDate, season.EndDate);

                // Date of Birth presence check
                if (athlete.DateOfBirth == default || athlete.DateOfBirth == DateOnly.MinValue)
                {
                    if (program.MinAge > 0 || program.MaxAge > 0)
                    {
                        return Result.Failure<GroupMembershipDto>(Error.Validation(
                            "MissingDateOfBirth",
                            "Athlete date of birth is required to verify age eligibility."));
                    }
                }
                else
                {
                    var competitionAge = AcademyAgePolicy.CompetitionAge(athlete.DateOfBirth, seasonRefYear);

                    // Rule 1: Over-age athletes are ALWAYS hard-blocked. Zero override permitted.
                    if (program.MaxAge > 0 && competitionAge > program.MaxAge)
                    {
                        return Result.Failure<GroupMembershipDto>(Error.Validation(
                            "AgeIneligibleOverAge",
                            $"Athlete competition age ({competitionAge}) exceeds maximum allowed age ({program.MaxAge}) for group '{group.NameEn}'. Over-age athletes cannot be enrolled."));
                    }

                    // Rule 2: Under-age athletes (playing up) allowed ONLY with ACADEMY_ENROLLMENTS_OVERRIDE permission and mandatory justification.
                    if (program.MinAge > 0 && competitionAge < program.MinAge)
                    {
                        var hasOverridePermission = _currentUser.HasPermission("ACADEMY_ENROLLMENTS_OVERRIDE") ||
                                                    _currentUser.HasPermission("academy-enrollments.override");

                        if (!hasOverridePermission)
                        {
                            return Result.Failure<GroupMembershipDto>(Error.Validation(
                                "AgeIneligibleUnderAge",
                                $"Athlete competition age ({competitionAge}) is below minimum allowed age ({program.MinAge}) for group '{group.NameEn}'. Under-age assignment requires ACADEMY_ENROLLMENTS_OVERRIDE permission."));
                        }

                        if (string.IsNullOrWhiteSpace(request.AgeOverrideJustification))
                        {
                            return Result.Failure<GroupMembershipDto>(Error.Validation(
                                "AgeIneligibleUnderAge",
                                $"Assigning an under-age player (competition age {competitionAge} vs minimum {program.MinAge}) requires a mandatory justification in the structured audit field."));
                        }

                        if (_auditService != null)
                        {
                            var auditDetails = JsonSerializer.Serialize(new
                            {
                                Action = "UnderAgeGroupAssignmentOverride",
                                AthleteId = athlete.Id,
                                GroupId = group.Id,
                                OfferingId = offering.Id,
                                ProgramId = program.Id,
                                SeasonId = season.Id,
                                SeasonReferenceYear = seasonRefYear,
                                AthleteBirthYear = athlete.DateOfBirth.Year,
                                CompetitionAge = competitionAge,
                                ProgramMinAge = program.MinAge,
                                ProgramMaxAge = program.MaxAge,
                                Justification = request.AgeOverrideJustification.Trim(),
                                AuthorizedBy = _currentUser.Id ?? Guid.Empty,
                                AuthorizedAt = DateTimeOffset.UtcNow
                            });

                            await _auditService.LogEntityChangeAsync(
                                "AgeOverride",
                                "GroupMembership",
                                null,
                                null,
                                auditDetails,
                                "AgeEligibilityOverride",
                                ct
                            );
                        }
                    }
                }
            }
        }

        // Check if athlete already has an active membership in this group
        var existingMemberships = await _membershipRepository.GetAllAsync(ct);
        var activeInGroup = existingMemberships.FirstOrDefault(m =>
            m.TenantId == tenantId &&
            m.GroupId == group.Id &&
            m.AthleteId == athlete.Id &&
            m.Status == GroupMembershipStatus.Active);

        if (activeInGroup != null)
            return Result.Failure<GroupMembershipDto>(Error.Conflict("Athlete already has an active membership in this training group."));

        var effectiveStartDate = request.StartDate ?? DateOnly.FromDateTime(DateTime.UtcNow);

        var membership = new GroupMembership
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            GroupId = group.Id,
            EnrollmentId = enrollment.Id,
            AthleteId = athlete.Id,
            StartDate = effectiveStartDate,
            EndDate = null,
            Status = GroupMembershipStatus.Active
        };

        group.ActiveMemberCount++;

        await _membershipRepository.AddAsync(membership, ct);
        _groupRepository.Update(group);
        await _unitOfWork.SaveChangesAsync(ct);

        return new GroupMembershipDto(
            membership.Id,
            group.Id,
            group.NameEn,
            group.NameAr,
            enrollment.Id,
            athlete.Id,
            $"{athlete.FirstNameEn} {athlete.LastNameEn}",
            $"{athlete.FirstNameAr} {athlete.LastNameAr}",
            membership.StartDate,
            membership.EndDate,
            membership.Status.ToString(),
            membership.TransferReason
        );
    }
}

// ==========================================
// 5. Remove Athlete from Group
// ==========================================
public sealed record RemoveAthleteFromGroupCommand(
    Guid GroupId,
    Guid MembershipId,
    string? Reason = null
) : IRequest<Result>;

public sealed class RemoveAthleteFromGroupCommandHandler : IRequestHandler<RemoveAthleteFromGroupCommand, Result>
{
    private readonly IAcademyRepository<TrainingGroup> _groupRepository;
    private readonly IAcademyRepository<GroupMembership> _membershipRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public RemoveAthleteFromGroupCommandHandler(
        IAcademyRepository<TrainingGroup> groupRepository,
        IAcademyRepository<GroupMembership> membershipRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _groupRepository = groupRepository;
        _membershipRepository = membershipRepository;
        _offeringRepository = offeringRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(RemoveAthleteFromGroupCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
            return Result.Failure(Error.Unauthorized("A valid tenant context is required."));

        var tenantId = _currentUser.TenantId.Value;

        var group = await _groupRepository.GetByIdAsync(request.GroupId, ct);
        if (group == null || group.TenantId != tenantId)
            return Result.Failure(Error.NotFound("Training group not found."));

        var offering = await _offeringRepository.GetByIdAsync(group.OfferingId, ct);
        if (offering == null || !MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, offering.BranchId))
            return Result.Failure(Error.Forbidden("You do not have authorization to manage groups for this branch."));

        var membership = await _membershipRepository.GetByIdAsync(request.MembershipId, ct);
        if (membership == null || membership.TenantId != tenantId || membership.GroupId != group.Id)
            return Result.Failure(Error.NotFound("Membership record not found in this group."));

        if (membership.Status != GroupMembershipStatus.Active)
            return Result.Failure(Error.Validation("Only active group memberships can be ended."));

        membership.Status = GroupMembershipStatus.Ended;
        membership.EndDate = DateOnly.FromDateTime(DateTime.UtcNow);
        membership.TransferReason = request.Reason ?? "Removed from group";

        group.ActiveMemberCount = Math.Max(0, group.ActiveMemberCount - 1);

        _membershipRepository.Update(membership);
        _groupRepository.Update(group);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}

// ==========================================
// 6. Governed Transfer Athlete Between Groups (S4-04)
// ==========================================
public sealed record TransferAthleteGroupCommand(
    Guid CurrentMembershipId,
    Guid TargetGroupId,
    string Reason,
    DateOnly? EffectiveDate = null,
    string? AgeOverrideJustification = null
) : IRequest<Result<GroupMembershipDto>>;

public sealed class TransferAthleteGroupCommandHandler : IRequestHandler<TransferAthleteGroupCommand, Result<GroupMembershipDto>>
{
    private readonly IAcademyRepository<TrainingGroup> _groupRepository;
    private readonly IAcademyRepository<GroupMembership> _membershipRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<AcademyProgram>? _programRepository;
    private readonly IAcademyRepository<AcademySeason>? _seasonRepository;
    private readonly IAuditService? _auditService;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public TransferAthleteGroupCommandHandler(
        IAcademyRepository<TrainingGroup> groupRepository,
        IAcademyRepository<GroupMembership> membershipRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IAcademyRepository<AcademyProgram>? programRepository = null,
        IAcademyRepository<AcademySeason>? seasonRepository = null,
        IAuditService? auditService = null)
    {
        _groupRepository = groupRepository;
        _membershipRepository = membershipRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _programRepository = programRepository;
        _seasonRepository = seasonRepository;
        _auditService = auditService;
    }

    public async Task<Result<GroupMembershipDto>> Handle(TransferAthleteGroupCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
            return Result.Failure<GroupMembershipDto>(Error.Unauthorized("A valid tenant context is required."));

        var tenantId = _currentUser.TenantId.Value;

        if (string.IsNullOrWhiteSpace(request.Reason))
            return Result.Failure<GroupMembershipDto>(Error.Validation("A transfer reason is required for governed group transfers."));

        var currentMembership = await _membershipRepository.GetByIdAsync(request.CurrentMembershipId, ct);
        if (currentMembership == null || currentMembership.TenantId != tenantId)
            return Result.Failure<GroupMembershipDto>(Error.NotFound("Current membership record not found."));

        if (currentMembership.Status != GroupMembershipStatus.Active)
            return Result.Failure<GroupMembershipDto>(Error.Validation("Only active group memberships can be transferred."));

        var currentGroup = await _groupRepository.GetByIdAsync(currentMembership.GroupId, ct);
        if (currentGroup == null || currentGroup.TenantId != tenantId)
            return Result.Failure<GroupMembershipDto>(Error.NotFound("Source training group not found."));

        var currentOffering = await _offeringRepository.GetByIdAsync(currentGroup.OfferingId, ct);
        if (currentOffering == null || !MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, currentOffering.BranchId))
            return Result.Failure<GroupMembershipDto>(Error.Forbidden("You do not have authorization to manage groups for the source branch."));

        if (request.TargetGroupId == currentGroup.Id)
            return Result.Failure<GroupMembershipDto>(Error.Validation("Target group cannot be the same as the source group."));

        var targetGroup = await _groupRepository.GetByIdAsync(request.TargetGroupId, ct);
        if (targetGroup == null || targetGroup.TenantId != tenantId)
            return Result.Failure<GroupMembershipDto>(Error.NotFound("Target training group not found."));

        var targetOffering = await _offeringRepository.GetByIdAsync(targetGroup.OfferingId, ct);
        if (targetOffering == null || !MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, targetOffering.BranchId))
            return Result.Failure<GroupMembershipDto>(Error.Forbidden("You do not have authorization to manage groups for the target branch."));

        // Both groups must belong to the same program offering for an internal cohort transfer
        if (targetGroup.OfferingId != currentGroup.OfferingId)
            return Result.Failure<GroupMembershipDto>(Error.Validation("Governed group transfers can only be performed between groups belonging to the same program offering."));

        if (targetGroup.Status != TrainingGroupStatus.Active)
            return Result.Failure<GroupMembershipDto>(Error.Validation("Target training group is not active."));

        if (GroupCapacityPolicy.IsFull(targetGroup.ActiveMemberCount, targetGroup.MaxCapacity))
            return Result.Failure<GroupMembershipDto>(Error.Conflict("CapacityExceeded", $"Target group has reached maximum capacity ({targetGroup.MaxCapacity}). Please join the waitlist."));

        var athlete = await _athleteRepository.GetByIdAsync(currentMembership.AthleteId, ct);
        if (athlete == null || athlete.TenantId != tenantId)
            return Result.Failure<GroupMembershipDto>(Error.NotFound("Athlete not found."));

        // Authoritative Age Eligibility & Season Anchor Check for Target Group (DEF-003)
        if (_programRepository != null && _seasonRepository != null)
        {
            var targetProgram = await _programRepository.GetByIdAsync(targetOffering.ProgramId, ct);
            var targetSeason = await _seasonRepository.GetByIdAsync(targetOffering.SeasonId, ct);

            if (targetProgram != null && targetSeason != null)
            {
                var seasonRefYear = AcademyAgePolicy.SeasonReferenceYear(targetSeason.StartDate, targetSeason.EndDate);

                // Date of Birth presence check
                if (athlete.DateOfBirth == default || athlete.DateOfBirth == DateOnly.MinValue)
                {
                    if (targetProgram.MinAge > 0 || targetProgram.MaxAge > 0)
                    {
                        return Result.Failure<GroupMembershipDto>(Error.Validation(
                            "MissingDateOfBirth",
                            "Athlete date of birth is required to verify age eligibility."));
                    }
                }
                else
                {
                    var competitionAge = AcademyAgePolicy.CompetitionAge(athlete.DateOfBirth, seasonRefYear);

                    // Rule 1: Over-age athletes are ALWAYS hard-blocked. Zero override permitted.
                    if (targetProgram.MaxAge > 0 && competitionAge > targetProgram.MaxAge)
                    {
                        return Result.Failure<GroupMembershipDto>(Error.Validation(
                            "AgeIneligibleOverAge",
                            $"Athlete competition age ({competitionAge}) exceeds maximum allowed age ({targetProgram.MaxAge}) for target group '{targetGroup.NameEn}'. Over-age athletes cannot be enrolled."));
                    }

                    // Rule 2: Under-age athletes (playing up) allowed ONLY with ACADEMY_ENROLLMENTS_OVERRIDE permission and mandatory justification.
                    if (targetProgram.MinAge > 0 && competitionAge < targetProgram.MinAge)
                    {
                        var hasOverridePermission = _currentUser.HasPermission("ACADEMY_ENROLLMENTS_OVERRIDE") ||
                                                    _currentUser.HasPermission("academy-enrollments.override");

                        if (!hasOverridePermission)
                        {
                            return Result.Failure<GroupMembershipDto>(Error.Validation(
                                "AgeIneligibleUnderAge",
                                $"Athlete competition age ({competitionAge}) is below minimum allowed age ({targetProgram.MinAge}) for target group '{targetGroup.NameEn}'. Under-age transfer requires ACADEMY_ENROLLMENTS_OVERRIDE permission."));
                        }

                        if (string.IsNullOrWhiteSpace(request.AgeOverrideJustification))
                        {
                            return Result.Failure<GroupMembershipDto>(Error.Validation(
                                "AgeIneligibleUnderAge",
                                $"Transferring an under-age player (competition age {competitionAge} vs minimum {targetProgram.MinAge}) requires a mandatory justification in the structured audit field."));
                        }

                        if (_auditService != null)
                        {
                            var auditDetails = JsonSerializer.Serialize(new
                            {
                                Action = "UnderAgeGroupTransferOverride",
                                AthleteId = athlete.Id,
                                SourceGroupId = currentGroup.Id,
                                TargetGroupId = targetGroup.Id,
                                TargetOfferingId = targetOffering.Id,
                                ProgramId = targetProgram.Id,
                                SeasonId = targetSeason.Id,
                                SeasonReferenceYear = seasonRefYear,
                                AthleteBirthYear = athlete.DateOfBirth.Year,
                                CompetitionAge = competitionAge,
                                ProgramMinAge = targetProgram.MinAge,
                                ProgramMaxAge = targetProgram.MaxAge,
                                Justification = request.AgeOverrideJustification.Trim(),
                                AuthorizedBy = _currentUser.Id ?? Guid.Empty,
                                AuthorizedAt = DateTimeOffset.UtcNow
                            });

                            await _auditService.LogEntityChangeAsync(
                                "AgeOverride",
                                "GroupMembership",
                                null,
                                null,
                                auditDetails,
                                "AgeEligibilityOverride",
                                ct
                            );
                        }
                    }
                }
            }
        }

        var transferDate = request.EffectiveDate ?? DateOnly.FromDateTime(DateTime.UtcNow);

        // 1. Close current membership with full audit reason
        currentMembership.Status = GroupMembershipStatus.Transferred;
        currentMembership.EndDate = transferDate;
        currentMembership.TransferReason = request.Reason.Trim();
        currentGroup.ActiveMemberCount = Math.Max(0, currentGroup.ActiveMemberCount - 1);

        // 2. Open new membership in target group
        var newMembership = new GroupMembership
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            GroupId = targetGroup.Id,
            EnrollmentId = currentMembership.EnrollmentId,
            AthleteId = currentMembership.AthleteId,
            StartDate = transferDate,
            EndDate = null,
            Status = GroupMembershipStatus.Active,
            TransferReason = $"Transferred from group '{currentGroup.NameEn}': {request.Reason.Trim()}"
        };

        targetGroup.ActiveMemberCount++;

        _membershipRepository.Update(currentMembership);
        _groupRepository.Update(currentGroup);
        await _membershipRepository.AddAsync(newMembership, ct);
        _groupRepository.Update(targetGroup);
        await _unitOfWork.SaveChangesAsync(ct);

        return new GroupMembershipDto(
            newMembership.Id,
            targetGroup.Id,
            targetGroup.NameEn,
            targetGroup.NameAr,
            newMembership.EnrollmentId,
            athlete.Id,
            $"{athlete.FirstNameEn} {athlete.LastNameEn}",
            $"{athlete.FirstNameAr} {athlete.LastNameAr}",
            newMembership.StartDate,
            newMembership.EndDate,
            newMembership.Status.ToString(),
            newMembership.TransferReason
        );
    }
}

// ==========================================
// 7. Assign Coach to Group (S4-03)
// ==========================================
public sealed record AssignGroupCoachCommand(
    Guid GroupId,
    Guid StaffMemberId,
    GroupCoachRole Role,
    DateOnly? AssignedDate = null
) : IRequest<Result<GroupCoachDto>>;

public sealed class AssignGroupCoachCommandHandler : IRequestHandler<AssignGroupCoachCommand, Result<GroupCoachDto>>
{
    private readonly IAcademyRepository<TrainingGroup> _groupRepository;
    private readonly IAcademyRepository<TrainingGroupCoach> _coachRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly IStaffReader _staffReader;
    private readonly IAcademySportsContract _sportsCoreContract;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public AssignGroupCoachCommandHandler(
        IAcademyRepository<TrainingGroup> groupRepository,
        IAcademyRepository<TrainingGroupCoach> coachRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyRepository<AcademyProgram> programRepository,
        IStaffReader staffReader,
        IAcademySportsContract sportsCoreContract,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _groupRepository = groupRepository;
        _coachRepository = coachRepository;
        _offeringRepository = offeringRepository;
        _programRepository = programRepository;
        _staffReader = staffReader;
        _sportsCoreContract = sportsCoreContract;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<GroupCoachDto>> Handle(AssignGroupCoachCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
            return Result.Failure<GroupCoachDto>(Error.Unauthorized("A valid tenant context is required."));

        var tenantId = _currentUser.TenantId.Value;

        var group = await _groupRepository.GetByIdAsync(request.GroupId, ct);
        if (group == null || group.TenantId != tenantId)
            return Result.Failure<GroupCoachDto>(Error.NotFound("Training group not found."));

        var offering = await _offeringRepository.GetByIdAsync(group.OfferingId, ct);
        if (offering == null || !MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, offering.BranchId))
            return Result.Failure<GroupCoachDto>(Error.Forbidden("You do not have authorization to manage groups for this branch."));

        var program = await _programRepository.GetByIdAsync(offering.ProgramId, ct);
        if (program == null || program.TenantId != tenantId)
            return Result.Failure<GroupCoachDto>(Error.NotFound("Program definition not found."));

        // 1. Verify staff member identity via IStaffReader
        var staffResult = await _staffReader.GetByIdAsync(tenantId, request.StaffMemberId, ct);
        if (!staffResult.IsSuccess || !staffResult.Value.IsActive)
            return Result.Failure<GroupCoachDto>(Error.NotFound("Staff member not found or inactive in HRMS."));

        var staff = staffResult.Value;

        // 2. Verify coach sport suitability and license validity via ISportsCoreContract
        var isQualified = await _sportsCoreContract.IsCoachQualifiedForSportAsync(
            tenantId,
            request.StaffMemberId,
            program.SportId,
            program.DisciplineId,
            ct);

        if (!isQualified)
            return Result.Failure<GroupCoachDto>(Error.Validation($"Staff member '{staff.FullName}' does not possess an active, valid SportsCore qualification or license for this program's sport."));

        // 3. Check for existing active assignment in this group
        var existingCoaches = await _coachRepository.GetAllAsync(ct);
        var alreadyAssigned = existingCoaches.Any(c =>
            c.TenantId == tenantId &&
            c.GroupId == group.Id &&
            c.StaffMemberId == request.StaffMemberId &&
            c.IsActive &&
            c.UnassignedDate == null);

        if (alreadyAssigned)
            return Result.Failure<GroupCoachDto>(Error.Conflict($"Coach '{staff.FullName}' is already assigned to this training group."));

        var assignedDate = request.AssignedDate ?? DateOnly.FromDateTime(DateTime.UtcNow);

        var groupCoach = new TrainingGroupCoach
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            GroupId = group.Id,
            StaffMemberId = request.StaffMemberId,
            Role = request.Role,
            AssignedDate = assignedDate,
            UnassignedDate = null,
            IsActive = true
        };

        await _coachRepository.AddAsync(groupCoach, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return new GroupCoachDto(
            groupCoach.Id,
            group.Id,
            groupCoach.StaffMemberId,
            staff.FullName,
            staff.Email,
            groupCoach.Role.ToString(),
            groupCoach.AssignedDate,
            groupCoach.UnassignedDate,
            groupCoach.IsActive
        );
    }
}

// ==========================================
// 8. Remove Coach from Group
// ==========================================
public sealed record RemoveGroupCoachCommand(
    Guid GroupId,
    Guid CoachAssignmentId
) : IRequest<Result>;

public sealed class RemoveGroupCoachCommandHandler : IRequestHandler<RemoveGroupCoachCommand, Result>
{
    private readonly IAcademyRepository<TrainingGroup> _groupRepository;
    private readonly IAcademyRepository<TrainingGroupCoach> _coachRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public RemoveGroupCoachCommandHandler(
        IAcademyRepository<TrainingGroup> groupRepository,
        IAcademyRepository<TrainingGroupCoach> coachRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _groupRepository = groupRepository;
        _coachRepository = coachRepository;
        _offeringRepository = offeringRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(RemoveGroupCoachCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
            return Result.Failure(Error.Unauthorized("A valid tenant context is required."));

        var tenantId = _currentUser.TenantId.Value;

        var group = await _groupRepository.GetByIdAsync(request.GroupId, ct);
        if (group == null || group.TenantId != tenantId)
            return Result.Failure(Error.NotFound("Training group not found."));

        var offering = await _offeringRepository.GetByIdAsync(group.OfferingId, ct);
        if (offering == null || !MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, offering.BranchId))
            return Result.Failure(Error.Forbidden("You do not have authorization to manage groups for this branch."));

        var coach = await _coachRepository.GetByIdAsync(request.CoachAssignmentId, ct);
        if (coach == null || coach.TenantId != tenantId || coach.GroupId != group.Id)
            return Result.Failure(Error.NotFound("Coach assignment record not found in this group."));

        coach.IsActive = false;
        coach.UnassignedDate = DateOnly.FromDateTime(DateTime.UtcNow);

        _coachRepository.Update(coach);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
