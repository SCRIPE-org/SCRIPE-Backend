using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for DeleteAdminCommand
/// </summary>
public sealed class DeleteAdminCommandHandler : ICommandHandler<DeleteAdminCommand>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;

    public DeleteAdminCommandHandler(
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

    public async Task<Result> Handle(DeleteAdminCommand request, CancellationToken ct)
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
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("admins.delete", ct);
        if (accessibleTenantIds != null)
        {
             var adminTenantIds = admin.AdminRoles
                .Where(ar => ar.TenantId.HasValue)
                .Select(ar => ar.TenantId.Value)
                .ToList();

             if (adminTenantIds.Count == 0 && accessibleTenantIds.Any())
             {
                  return Error.NotFound("Admin not found");
             }

             if (adminTenantIds.Count > 0 && !adminTenantIds.Any(tid => accessibleTenantIds.Contains(tid)))
             {
                  return Error.NotFound("Admin not found"); 
             }

             if (admin.AdminRoles.All(ar => !ar.TenantId.HasValue) && accessibleTenantIds.Any())
             {
                 return Error.NotFound("Admin not found");
             }
        }

        _adminRepository.Delete(admin);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
