using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.DTOs.Leads;
using CRM.Application.Mapping;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Leads;

/// <summary>
/// Handler for GetLeadByIdQuery enforcing D4/B Row-Level Security, FLS masking, and tenant isolation.
/// </summary>
public sealed class GetLeadByIdQueryHandler : IRequestHandler<GetLeadByIdQuery, Result<CrmLeadDto>>
{
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly Core.Application.Abstractions.Crm.ICrmContactDirectoryReadService? _contactReadService;
    private readonly ICrmAccountContactRefRepository? _accountRepository;
    private readonly Core.Application.Abstractions.Crm.ICrmTenantUserLookupReader? _userLookupReader;
    private readonly Core.Application.Abstractions.Crm.ICrmTenantTeamLookupReader? _teamLookupReader;

    public GetLeadByIdQueryHandler(
        ICrmLeadRepository leadRepository,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        Core.Application.Abstractions.Crm.ICrmContactDirectoryReadService? contactReadService = null,
        ICrmAccountContactRefRepository? accountRepository = null,
        Core.Application.Abstractions.Crm.ICrmTenantUserLookupReader? userLookupReader = null,
        Core.Application.Abstractions.Crm.ICrmTenantTeamLookupReader? teamLookupReader = null
    )
    {
        _leadRepository = leadRepository;
        _visibilityPolicy = visibilityPolicy;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _contactReadService = contactReadService;
        _accountRepository = accountRepository;
        _userLookupReader = userLookupReader;
        _teamLookupReader = teamLookupReader;
    }

    public async Task<Result<CrmLeadDto>> Handle(GetLeadByIdQuery request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden(
                "CRM_TENANT_CONTEXT_REQUIRED",
                "A valid tenant context is required."
            );
        }

        var callerUserId = _currentUser.Id;
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
        {
            return Error.Unauthorized(
                "NotAuthenticated",
                "An authenticated user context is required."
            );
        }

        if (!_currentUser.IsSystemProtectedUser && !_currentUser.HasPermission("crm.leads.read"))
        {
            return Error.Forbidden("Forbidden", "You do not have permission to read leads.");
        }

        Guid targetId;
        if (request.LeadId.HasValue)
        {
            targetId = request.LeadId.Value;
        }
        else if (!string.IsNullOrWhiteSpace(request.EncryptedId))
        {
            var decrypted = _idEncryption.TryDecrypt(request.EncryptedId);
            if (!decrypted.HasValue || decrypted.Value == Guid.Empty)
            {
                return Error.NotFound("NotFound", "Lead was not found.");
            }
            targetId = decrypted.Value;
        }
        else
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var lead = await _leadRepository.GetByIdAsync(targetId, ct);
        if (lead == null || lead.IsDeleted || lead.TenantId != tenantId.Value)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var callerTeamIds = request.CallerTeamIds ?? Array.Empty<Guid>();

        var canView = await _visibilityPolicy.CanViewRecordAsync(
            lead,
            tenantId.Value,
            callerUserId.Value,
            callerTeamIds,
            DateTime.UtcNow,
            CrmGrantEntityType.Lead,
            ct
        );

        if (!canView)
        {
            // Indistinguishable 404 to prevent intra-tenant enumeration or existence oracles
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.leads",
            ct
        );
        var displayNames =
            await CRM.Application.Common.CrmDisplayNameResolutionHelper.ResolveForLeadsAsync(
                tenantId.Value,
                [lead],
                _contactReadService,
                _accountRepository,
                _userLookupReader,
                _teamLookupReader,
                ct
            );
        return CrmLeadDtoMapper.MapToDto(
            lead,
            restrictedFields,
            _idEncryption,
            isReplay: false,
            displayNames.GetValueOrDefault(lead.Id)
        );
    }
}
