using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.UserGroup;


// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•
// CREATE
// â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•â•

/// <summary>
/// Executes the business operations for processing the <see cref="CreateUserGroup"/> command.
/// Integrates with atomic database tracking changes, and ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class CreateUserGroupCommandHandler : IRequestHandler<CreateUserGroupCommand, Result<string>>
{
    private readonly IUserGroupRepository _repo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ITenantQuotaService _quotaService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public CreateUserGroupCommandHandler(
        IUserGroupRepository repo,
        IIdentityUnitOfWork unitOfWork,
        ITenantQuotaService quotaService,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _quotaService = quotaService;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result<string>> Handle(CreateUserGroupCommand request, CancellationToken ct)
    {
        // TenantId is optional â€” null means a system-level group (like system roles)
        Guid? tenantId = request.TenantId;

        if (await _repo.CodeExistsInTenantAsync(request.Code, tenantId, ct: ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["entity.alreadyExists", new { entity = "Code" }]
            );
        }

        // ===== QUOTA CHECK + CREATE (Transaction with execution strategy support) =====
        Guid groupId = Guid.Empty;

        var txResult = await _unitOfWork.ExecuteInTransactionAsync<Result<string>>(async (cancellationToken) =>
        {
            if (tenantId.HasValue)
            {
                var quotaResult = await _quotaService.CanCreateUserGroupAsync(tenantId.Value, cancellationToken);
                if (quotaResult.IsFailure)
                {
                    return Error.Validation(quotaResult.Error.Message);
                }
            }

            var group = new Identity.Domain.Entities.UserGroup
            {
                Id = Guid.NewGuid(),
                NameEn = request.NameEn,
                NameAr = request.NameAr,
                Code = request.Code,
                DescriptionEn = request.DescriptionEn,
                DescriptionAr = request.DescriptionAr,
                TenantId = tenantId,
                IsActive = true,
            };

            await _repo.AddAsync(group, cancellationToken);

            // Process roles
            if (request.RoleIds != null && request.RoleIds.Count > 0)
            {
                var roleIds = request
                    .RoleIds.Select(id => _idEncryption.TryDecrypt(id))
                    .Where(id => id.HasValue && id.Value != Guid.Empty)
                    .Select(id => id!.Value)
                    .ToList();
                await _repo.SetRolesAsync(group.Id, roleIds, cancellationToken);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            groupId = group.Id;
            return _idEncryption.Encrypt(group.Id);
        }, ct);

        if (txResult.IsFailure)
            return txResult;

        // Notify quota counter system of the new user group (outside transaction, after commit)
        if (tenantId.HasValue)
            await _quotaService.OnResourceCreatedAsync(tenantId.Value, "usergroup", ct);

        return txResult;
    }
}
