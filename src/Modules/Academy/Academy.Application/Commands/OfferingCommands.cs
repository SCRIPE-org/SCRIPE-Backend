using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;

namespace Academy.Application.Commands;

public sealed record CreateProgramOfferingCommand(
    Guid ProgramId,
    Guid BranchId,
    Guid SeasonId,
    Guid? ExternalLocationId,
    string NameEn,
    string NameAr,
    DateOnly StartDate,
    DateOnly EndDate,
    int MaxCapacity,
    int MinCapacity = 1,
    Guid? CatalogPriceDefinitionId = null
) : ICommand<ProgramOfferingDto>, IRequireFeature, IIdempotentCommand, IHasRestrictableFields
{
    public string RequiredFeatureName => "Academy.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RestrictableResource => "academy-offerings";
}

public sealed class CreateProgramOfferingCommandHandler
    : IRequestHandler<CreateProgramOfferingCommand, Result<ProgramOfferingDto>>
{
    private readonly IAcademyRepository<ProgramOffering> _offeringRepository;
    private readonly IAcademyRepository<AcademyProgram> _programRepository;
    private readonly IAcademyRepository<AcademySeason> _seasonRepository;
    private readonly IAcademyRepository<ExternalLocation> _locationRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IOperationalScopeAccessResolver _scopeResolver;

    public CreateProgramOfferingCommandHandler(
        IAcademyRepository<ProgramOffering> offeringRepository,
        IAcademyRepository<AcademyProgram> programRepository,
        IAcademyRepository<AcademySeason> seasonRepository,
        IAcademyRepository<ExternalLocation> locationRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IOperationalScopeAccessResolver scopeResolver
    )
    {
        _offeringRepository = offeringRepository;
        _programRepository = programRepository;
        _seasonRepository = seasonRepository;
        _locationRepository = locationRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
        _scopeResolver = scopeResolver ?? throw new ArgumentNullException(nameof(scopeResolver));
    }

    public async Task<Result<ProgramOfferingDto>> Handle(
        CreateProgramOfferingCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<ProgramOfferingDto>(
                Error.Unauthorized("A valid tenant context is required.")
            );
        }

        var tenantId = _currentUser.TenantId.Value;

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !await _scopeResolver.CanAccessBranchAsync(
                tenantId,
                request.BranchId,
                "branches.scope-override",
                ct
            )
        )
        {
            return Result.Failure<ProgramOfferingDto>(
                Error.Forbidden(
                    "You do not have authorization to manage offerings for this branch."
                )
            );
        }

        if (string.IsNullOrWhiteSpace(request.NameEn))
        {
            return Result.Failure<ProgramOfferingDto>(
                Error.Validation("NameEn", "English offering name is required.")
            );
        }

        if (string.IsNullOrWhiteSpace(request.NameAr))
        {
            return Result.Failure<ProgramOfferingDto>(
                Error.Validation("NameAr", "Arabic offering name is required.")
            );
        }

        if (request.EndDate < request.StartDate)
        {
            return Result.Failure<ProgramOfferingDto>(
                Error.Validation("EndDate", "End date must be on or after start date.")
            );
        }

        if (request.MinCapacity < 1 || request.MaxCapacity < request.MinCapacity)
        {
            return Result.Failure<ProgramOfferingDto>(
                Error.Validation(
                    "Capacity",
                    "Invalid capacity bounds (MinCapacity >= 1 and MaxCapacity >= MinCapacity)."
                )
            );
        }

        // 2. Validate Program exists
        var program = await _programRepository.GetByIdAsync(request.ProgramId, ct);
        if (program == null || program.TenantId != tenantId || program.IsDeleted)
        {
            return Result.Failure<ProgramOfferingDto>(
                Error.NotFound("Associated Program does not exist.")
            );
        }

        // 3. Validate Season exists
        var season = await _seasonRepository.GetByIdAsync(request.SeasonId, ct);
        if (season == null || season.TenantId != tenantId || season.IsDeleted)
        {
            return Result.Failure<ProgramOfferingDto>(
                Error.NotFound("Associated Season does not exist.")
            );
        }

        // 4. Validate ExternalLocation if provided
        if (request.ExternalLocationId.HasValue)
        {
            var location = await _locationRepository.GetByIdAsync(
                request.ExternalLocationId.Value,
                ct
            );
            if (location == null || location.TenantId != tenantId || location.IsDeleted)
            {
                return Result.Failure<ProgramOfferingDto>(
                    Error.NotFound("Associated External Location does not exist.")
                );
            }
        }

        var offering = new ProgramOffering
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            ProgramId = request.ProgramId,
            BranchId = request.BranchId,
            SeasonId = request.SeasonId,
            ExternalLocationId = request.ExternalLocationId,
            NameEn = request.NameEn.Trim(),
            NameAr = request.NameAr.Trim(),
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            MaxCapacity = request.MaxCapacity,
            MinCapacity = request.MinCapacity,
            EnrolledCount = 0,
            CatalogPriceDefinitionId = request.CatalogPriceDefinitionId,
            Status = OfferingStatus.Draft,
        };

        await _offeringRepository.AddAsync(offering, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        var dto = new ProgramOfferingDto(
            offering.Id,
            offering.ProgramId,
            offering.BranchId,
            offering.SeasonId,
            offering.ExternalLocationId,
            offering.NameEn,
            offering.NameAr,
            offering.StartDate,
            offering.EndDate,
            offering.MaxCapacity,
            offering.MinCapacity,
            offering.EnrolledCount,
            offering.CatalogPriceDefinitionId,
            offering.Status.ToString()
        );

        return Result<ProgramOfferingDto>.Success(dto);
    }
}
