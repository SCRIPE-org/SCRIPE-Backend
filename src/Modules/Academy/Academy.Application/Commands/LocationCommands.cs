using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Academy.Application.Abstractions;
using Academy.Application.DTOs;
using Academy.Domain.Entities;

namespace Academy.Application.Commands;

public sealed record CreateExternalLocationCommand(
    Guid? BranchId,
    string NameEn,
    string NameAr,
    string? Address,
    string? ContactName,
    string? ContactPhone,
    string? Notes
) : IRequest<Result<ExternalLocationDto>>;

public sealed class CreateExternalLocationCommandHandler : IRequestHandler<CreateExternalLocationCommand, Result<ExternalLocationDto>>
{
    private readonly IAcademyRepository<ExternalLocation> _locationRepository;
    private readonly IAcademyUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public CreateExternalLocationCommandHandler(
        IAcademyRepository<ExternalLocation> locationRepository,
        IAcademyUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _locationRepository = locationRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<ExternalLocationDto>> Handle(CreateExternalLocationCommand request, CancellationToken ct)
    {
        if (_currentUser.TenantId == null)
        {
            return Result.Failure<ExternalLocationDto>(Error.Unauthorized("A valid tenant context is required."));
        }

        if (string.IsNullOrWhiteSpace(request.NameEn))
        {
            return Result.Failure<ExternalLocationDto>(Error.Validation("NameEn", "English location name is required."));
        }

        if (string.IsNullOrWhiteSpace(request.NameAr))
        {
            return Result.Failure<ExternalLocationDto>(Error.Validation("NameAr", "Arabic location name is required."));
        }

        var location = new ExternalLocation
        {
            Id = Guid.NewGuid(),
            TenantId = _currentUser.TenantId,
            BranchId = request.BranchId,
            NameEn = request.NameEn.Trim(),
            NameAr = request.NameAr.Trim(),
            Address = request.Address?.Trim(),
            ContactName = request.ContactName?.Trim(),
            ContactPhone = request.ContactPhone?.Trim(),
            Notes = request.Notes?.Trim(),
            AvailabilityDisclaimer = "Externally managed - availability unverified",
            IsActive = true
        };

        await _locationRepository.AddAsync(location, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        var dto = new ExternalLocationDto(
            location.Id,
            location.BranchId,
            location.NameEn,
            location.NameAr,
            location.Address,
            location.ContactName,
            location.ContactPhone,
            location.Notes,
            location.AvailabilityDisclaimer,
            location.IsActive
        );

        return Result<ExternalLocationDto>.Success(dto);
    }
}
