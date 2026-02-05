using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for UpdateAdminCommand
/// </summary>
public sealed class UpdateAdminCommandHandler : ICommandHandler<UpdateAdminCommand>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;

    public UpdateAdminCommandHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork,
        IDataScopeService dataScopeService
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
    }

    public async Task<Result> Handle(UpdateAdminCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid admin ID");
        }

        var admin = await _adminRepository.GetWithRolesAsync(id, ct);
        if (admin == null)
        {
            return Error.NotFound("Admin not found");
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("admins.update", ct);
        if (accessibleTenantIds != null)
        {
             var adminTenantIds = admin.AdminRoles
                .Where(ar => ar.TenantId.HasValue)
                .Select(ar => ar.TenantId.Value)
                .ToList();

             // If admin has no tenant roles (Global) and I am restricted -> Hidden
             if (adminTenantIds.Count == 0 && accessibleTenantIds.Any())       
             {
                  return Error.NotFound("Admin not found");
             }

             // If admin has tenant roles, I must have access to at least one
             if (adminTenantIds.Count > 0 && !adminTenantIds.Any(tid => accessibleTenantIds.Contains(tid)))
             {
                  return Error.NotFound("Admin not found"); 
             }
             
             // If global admin and I am restricted -> Hidden
             if (admin.AdminRoles.All(ar => !ar.TenantId.HasValue) && accessibleTenantIds.Any())
             {
                 return Error.NotFound("Admin not found");
             }
        }

        if (request.FirstName != null)
            admin.FirstName = request.FirstName;

        if (request.LastName != null)
            admin.LastName = request.LastName;

        if (request.PhoneNumber != null)
            admin.PhoneNumber = request.PhoneNumber;

        if (request.Notes != null)
            admin.Notes = request.Notes;

        if (request.IsActive.HasValue)
            admin.IsActive = request.IsActive.Value;

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
