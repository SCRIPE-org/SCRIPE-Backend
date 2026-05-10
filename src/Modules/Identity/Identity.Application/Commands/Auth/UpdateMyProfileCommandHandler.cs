using Identity.Application.Abstractions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Handler for UpdateMyProfileCommand — self-service profile update.
/// Only allows updating personal info (FirstName, LastName, PhoneNumber).
/// Uses AdminId from JWT claims — no data scope check needed (admin is editing their own profile).
/// </summary>
public sealed class UpdateMyProfileCommandHandler : ICommandHandler<UpdateMyProfileCommand>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;

    public UpdateMyProfileCommandHandler(
        IAdminRepository adminRepository,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateMyProfileCommand request, CancellationToken ct)
    {
        var admin = await _adminRepository.GetByIdAsync(request.AdminId, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Track changes for audit
        var changes = new List<string>();

        if (request.FirstName != null && request.FirstName != admin.FirstName)
        {
            changes.Add($"FirstName: '{admin.FirstName}' → '{request.FirstName}'");
            admin.FirstName = request.FirstName;
        }

        if (request.LastName != null && request.LastName != admin.LastName)
        {
            changes.Add($"LastName: '{admin.LastName}' → '{request.LastName}'");
            admin.LastName = request.LastName;
        }

        if (request.PhoneNumber != null && request.PhoneNumber != admin.PhoneNumber)
        {
            changes.Add($"PhoneNumber: '{admin.PhoneNumber}' → '{request.PhoneNumber}'");
            admin.PhoneNumber = request.PhoneNumber;
        }

        if (changes.Count == 0)
        {
            return Result.Success(); // Nothing changed
        }

        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.ProfileUpdated,
            System.Text.Json.JsonSerializer.Serialize(
                new { AdminId = request.AdminId, Changes = changes }
            ),
            ct
        );

        return Result.Success();
    }
}
