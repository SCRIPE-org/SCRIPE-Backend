using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Application.Security;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Academy.Domain.Policies;

namespace Academy.Application.Queries;

public sealed record GetEnrollmentsQuery(
    Guid? OfferingId = null,
    Guid? AthleteId = null,
    string? Status = null,
    string? BillingStatus = null,
    Guid? BranchId = null
) : IRequest<Result<IReadOnlyList<EnrollmentDto>>>;

public sealed class GetEnrollmentsQueryHandler : IRequestHandler<GetEnrollmentsQuery, Result<IReadOnlyList<EnrollmentDto>>>
{
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly ICurrentUser _currentUser;

    public GetEnrollmentsQueryHandler(
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        ICurrentUser currentUser)
    {
        _enrollmentRepository = enrollmentRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<EnrollmentDto>>> Handle(GetEnrollmentsQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<IReadOnlyList<EnrollmentDto>>(Error.Unauthorized("A valid tenant context is required."));
        }

        var tenantId = _currentUser.TenantId.Value;

        if (request.BranchId.HasValue && !MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, request.BranchId.Value))
        {
            return Result.Failure<IReadOnlyList<EnrollmentDto>>(Error.Forbidden("Access to enrollments in this branch is not authorized."));
        }

        var enrollments = await _enrollmentRepository.FindAsync(e => e.TenantId == tenantId, ct);

        if (request.OfferingId.HasValue)
        {
            enrollments = enrollments.Where(e => e.OfferingId == request.OfferingId.Value).ToList();
        }

        if (request.AthleteId.HasValue)
        {
            enrollments = enrollments.Where(e => e.AthleteId == request.AthleteId.Value).ToList();
        }

        if (!string.IsNullOrWhiteSpace(request.Status) && Enum.TryParse<EnrollmentStatus>(request.Status, true, out var status))
        {
            enrollments = enrollments.Where(e => e.Status == status).ToList();
        }

        if (!string.IsNullOrWhiteSpace(request.BillingStatus) && Enum.TryParse<BillingStatus>(request.BillingStatus, true, out var bStatus))
        {
            enrollments = enrollments.Where(e => e.BillingStatus == bStatus).ToList();
        }

        var athletes = (await _athleteRepository.FindAsync(a => a.TenantId == tenantId, ct))
            .ToDictionary(a => a.Id);
        var offerings = (await _offeringRepository.FindAsync(o => o.TenantId == tenantId, ct))
            .ToDictionary(o => o.Id);

        var list = new List<EnrollmentDto>();

        foreach (var e in enrollments)
        {
            athletes.TryGetValue(e.AthleteId, out var athlete);
            offerings.TryGetValue(e.OfferingId, out var offering);

            // Filter out enrollments belonging to branches caller cannot access (P0-05)
            if (offering != null && !MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, offering.BranchId))
            {
                continue;
            }

            if (request.BranchId.HasValue && offering?.BranchId != request.BranchId.Value)
            {
                continue;
            }

            list.Add(new EnrollmentDto(
                e.Id,
                e.AthleteId,
                athlete != null ? $"{athlete.FirstNameEn} {athlete.LastNameEn}" : null,
                athlete != null ? $"{athlete.FirstNameAr} {athlete.LastNameAr}" : null,
                e.OfferingId,
                offering?.NameEn,
                offering?.NameAr,
                e.EnrollmentDate,
                e.Status.ToString(),
                e.CatalogPriceId,
                e.PriceAmount,
                e.PriceCurrency,
                e.BillingStatus.ToString(),
                e.FinanceInvoiceReference,
                e.Notes,
                e.PayerPartyId,
                e.TrialId,
                athlete?.DateOfBirth,
                athlete != null ? AcademyAgePolicy.ExactAge(athlete.DateOfBirth, DateOnly.FromDateTime(DateTime.UtcNow)) : null,
                null,
                e.IsAgeOverride
            ));
        }

        IReadOnlyList<EnrollmentDto> dtos = list;
        return Result<IReadOnlyList<EnrollmentDto>>.Success(dtos);
    }
}

public sealed record GetEnrollmentByIdQuery(Guid EnrollmentId) : IRequest<Result<EnrollmentDto>>;

public sealed class GetEnrollmentByIdQueryHandler : IRequestHandler<GetEnrollmentByIdQuery, Result<EnrollmentDto>>
{
    private readonly IAcademyRepository<AcademyEnrollment> _enrollmentRepository;
    private readonly IAcademyRepository<AcademyAthlete> _athleteRepository;
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly ICurrentUser _currentUser;

    public GetEnrollmentByIdQueryHandler(
        IAcademyRepository<AcademyEnrollment> enrollmentRepository,
        IAcademyRepository<AcademyAthlete> athleteRepository,
        IAcademyRepository<ProgramOffering> offeringRepository,
        ICurrentUser currentUser)
    {
        _enrollmentRepository = enrollmentRepository;
        _athleteRepository = athleteRepository;
        _offeringRepository = offeringRepository;
        _currentUser = currentUser;
    }

    public async Task<Result<EnrollmentDto>> Handle(GetEnrollmentByIdQuery request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<EnrollmentDto>(Error.Unauthorized("A valid tenant context is required."));
        }

        var tenantId = _currentUser.TenantId.Value;
        var enrollment = await _enrollmentRepository.GetByIdAsync(request.EnrollmentId, ct);
        if (enrollment == null || enrollment.TenantId != tenantId)
        {
            return Result.Failure<EnrollmentDto>(Error.NotFound("Enrollment not found."));
        }

        var offering = await _offeringRepository.GetByIdAsync(enrollment.OfferingId, ct);
        if (offering == null || offering.TenantId != tenantId)
        {
            return Result.Failure<EnrollmentDto>(Error.NotFound("Offering not found."));
        }

        // Branch-level access authorization check (P0-05)
        if (!MultiBranchScopeEvaluator.CanAccessBranch(_currentUser, tenantId, offering.BranchId))
        {
            return Result.Failure<EnrollmentDto>(Error.NotFound("Enrollment not found.")); // IDOR-safe
        }

        var athlete = await _athleteRepository.GetByIdAsync(enrollment.AthleteId, ct);

        var dto = new EnrollmentDto(
            enrollment.Id,
            enrollment.AthleteId,
            athlete != null ? $"{athlete.FirstNameEn} {athlete.LastNameEn}" : null,
            athlete != null ? $"{athlete.FirstNameAr} {athlete.LastNameAr}" : null,
            enrollment.OfferingId,
            offering.NameEn,
            offering.NameAr,
            enrollment.EnrollmentDate,
            enrollment.Status.ToString(),
            enrollment.CatalogPriceId,
            enrollment.PriceAmount,
            enrollment.PriceCurrency,
            enrollment.BillingStatus.ToString(),
            enrollment.FinanceInvoiceReference,
            enrollment.Notes,
            enrollment.PayerPartyId,
            enrollment.TrialId,
            athlete?.DateOfBirth,
            athlete != null ? AcademyAgePolicy.ExactAge(athlete.DateOfBirth, DateOnly.FromDateTime(DateTime.UtcNow)) : null,
            null,
            enrollment.IsAgeOverride
        );

        return Result<EnrollmentDto>.Success(dto);
    }
}
