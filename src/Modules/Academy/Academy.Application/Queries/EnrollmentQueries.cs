using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Security;
using Academy.Application.Services;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Utilities;

namespace Academy.Application.Queries;

public sealed record GetEnrollmentsQuery(
    Guid? OfferingId = null,
    Guid? AthleteId = null,
    string? Status = null,
    string? BillingStatus = null,
    Guid? BranchId = null
) : IQuery<Result<IReadOnlyList<EnrollmentDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class GetEnrollmentsQueryHandler
    : IRequestHandler<GetEnrollmentsQuery, Result<IReadOnlyList<EnrollmentDto>>>
{
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly IAcademyAssignmentScopeGuard _assignmentScopeGuard;

    public GetEnrollmentsQueryHandler(
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver,
        IAcademyAssignmentScopeGuard assignmentScopeGuard
    )
    {
        _enrollmentRepository = enrollmentRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
        _assignmentScopeGuard = assignmentScopeGuard;
    }

    public async Task<Result<IReadOnlyList<EnrollmentDto>>> Handle(
        GetEnrollmentsQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<EnrollmentDto>>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver == null)
        {
            return Result.Failure<IReadOnlyList<EnrollmentDto>>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );
        }

        if (request.BranchId.HasValue && !_currentUser.IsSystemProtectedAdmin)
        {
            if (
                !await _scopeResolver!.CanAccessBranchAsync(
                    tenantId,
                    request.BranchId.Value,
                    "branches.scope-override",
                    ct
                )
            )
            {
                return Result.Failure<IReadOnlyList<EnrollmentDto>>(
                    Error.Forbidden("Access to enrollments in this branch is not authorized.")
                );
            }
        }

        var enrollments = await _enrollmentRepository.FindAsync(
            e => e.TenantId == tenantId && !e.IsDeleted,
            ct
        );

        if (request.OfferingId.HasValue)
        {
            enrollments = enrollments.Where(e => e.OfferingId == request.OfferingId.Value).ToList();
        }

        if (request.AthleteId.HasValue)
        {
            enrollments = enrollments.Where(e => e.AthleteId == request.AthleteId.Value).ToList();
        }

        if (
            !string.IsNullOrWhiteSpace(request.Status)
            && Enum.TryParse<EnrollmentStatus>(request.Status, true, out var status)
        )
        {
            enrollments = enrollments.Where(e => e.Status == status).ToList();
        }

        if (
            !string.IsNullOrWhiteSpace(request.BillingStatus)
            && Enum.TryParse<BillingStatus>(request.BillingStatus, true, out var bStatus)
        )
        {
            enrollments = enrollments.Where(e => e.BillingStatus == bStatus).ToList();
        }

        var athletes = (
            await _athleteRepository.FindAsync(a => a.TenantId == tenantId && !a.IsDeleted, ct)
        ).ToDictionary(a => a.Id);
        var offerings = (
            await _offeringRepository.FindAsync(o => o.TenantId == tenantId && !o.IsDeleted, ct)
        ).ToDictionary(o => o.Id);

        HashSet<Guid>? accessibleBranches = null;
        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver != null)
        {
            var distinctBranches = offerings.Values.Select(o => o.BranchId).Distinct().ToList();
            accessibleBranches =
                distinctBranches.Count == 0
                    ? new HashSet<Guid>()
                    : (
                        await _scopeResolver.GetAccessibleBranchIdsAsync(
                            tenantId,
                            distinctBranches,
                            "branches.scope-override",
                            ct
                        )
                    ).ToHashSet();
        }

        var isAssignmentRestricted = _assignmentScopeGuard?.IsAssignmentRestricted(
            "academy-enrollments.view",
            expansionPermission: null
        ) ?? false;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var list = new List<EnrollmentDto>();

        foreach (var e in enrollments)
        {
            athletes.TryGetValue(e.AthleteId, out var athlete);
            if (!offerings.TryGetValue(e.OfferingId, out var offering))
            {
                continue;
            }

            if (accessibleBranches != null && !accessibleBranches.Contains(offering.BranchId))
            {
                continue;
            }

            if (request.BranchId.HasValue && offering.BranchId != request.BranchId.Value)
            {
                continue;
            }

            if (
                isAssignmentRestricted
                && _assignmentScopeGuard != null
                && !await _assignmentScopeGuard.IsAssignedCoachForEnrollmentAsync(
                    tenantId,
                    e.Id,
                    ct
                )
            )
            {
                continue;
            }

            list.Add(EnrollmentCommercialHelper.ToDto(e, athlete, offering));
        }

        IReadOnlyList<EnrollmentDto> dtos = list;
        return Result<IReadOnlyList<EnrollmentDto>>.Success(dtos);
    }
}

public sealed record GetEnrollmentByIdQuery(Guid EnrollmentId)
    : IQuery<Result<EnrollmentDto>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

public sealed class GetEnrollmentByIdQueryHandler
    : IRequestHandler<GetEnrollmentByIdQuery, Result<EnrollmentDto>>
{
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver _scopeResolver;
    private readonly IAcademyAssignmentScopeGuard _assignmentScopeGuard;

    public GetEnrollmentByIdQueryHandler(
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver scopeResolver,
        IAcademyAssignmentScopeGuard assignmentScopeGuard
    )
    {
        _enrollmentRepository = enrollmentRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
        _assignmentScopeGuard = assignmentScopeGuard;
    }

    public async Task<Result<EnrollmentDto>> Handle(
        GetEnrollmentByIdQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null || _currentUser.TenantId == Guid.Empty)
        {
            return Result.Failure<EnrollmentDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (!_currentUser.IsSystemProtectedAdmin && _scopeResolver == null)
        {
            return Result.Failure<EnrollmentDto>(
                Error.Forbidden("Operational branch scope access resolver is required.")
            );
        }

        var enrollment = await _enrollmentRepository.GetByIdAsync(request.EnrollmentId, ct);
        if (enrollment == null || enrollment.TenantId != tenantId || enrollment.IsDeleted)
        {
            return Result.Failure<EnrollmentDto>(Error.NotFound("Enrollment not found."));
        }

        var offering = await _offeringRepository.GetByIdAsync(enrollment.OfferingId, ct);
        if (offering == null || offering.TenantId != tenantId || offering.IsDeleted)
        {
            return Result.Failure<EnrollmentDto>(Error.NotFound("Offering not found."));
        }

        if (!_currentUser.IsSystemProtectedAdmin)
        {
            if (
                !await _scopeResolver!.CanAccessBranchAsync(
                    tenantId,
                    offering.BranchId,
                    "branches.scope-override",
                    ct
                )
            )
            {
                return Result.Failure<EnrollmentDto>(Error.NotFound("Enrollment not found."));
            }
        }

        if (
            _assignmentScopeGuard?.IsAssignmentRestricted(
                "academy-enrollments.view",
                expansionPermission: null
            ) == true
            && !await _assignmentScopeGuard.IsAssignedCoachForEnrollmentAsync(
                tenantId,
                enrollment.Id,
                ct
            )
        )
        {
            return Result.Failure<EnrollmentDto>(Error.NotFound("Enrollment not found."));
        }

        var athlete = await _athleteRepository.GetByIdAsync(enrollment.AthleteId, ct);
        return Result<EnrollmentDto>.Success(
            EnrollmentCommercialHelper.ToDto(enrollment, athlete, offering)
        );
    }
}
