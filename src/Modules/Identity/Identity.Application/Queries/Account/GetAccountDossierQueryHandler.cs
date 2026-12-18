using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Admin;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query handler for <see cref="GetAccountDossierQuery"/>.
/// Loads personal B2B profile, multi-tenant/branch memberships, and dynamic custom fields for "identity.admin".
/// </summary>
public sealed class GetAccountDossierQueryHandler
    : IRequestHandler<GetAccountDossierQuery, Result<AccountDossierDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IAdminRepository _adminRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly ISetupAccountCustomFieldService? _customFieldService;
    private readonly IAccountPrincipalContextResolver? _principalResolver;
    private readonly IBranchOperationsReader? _branchReader;
    private readonly IOperationalScopeAccessResolver? _scopeAccessResolver;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAccountDossierQueryHandler"/>.
    /// </summary>
    public GetAccountDossierQueryHandler(
        ICurrentUser currentUser,
        IAdminRepository adminRepository,
        ISovereignAccountRepository sovereignRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer,
        ISetupAccountCustomFieldService? customFieldService = null,
        IAccountPrincipalContextResolver? principalResolver = null,
        IBranchOperationsReader? branchReader = null,
        IOperationalScopeAccessResolver? scopeAccessResolver = null
    )
    {
        _currentUser = currentUser;
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
        _customFieldService = customFieldService;
        _principalResolver = principalResolver;
        _branchReader = branchReader;
        _scopeAccessResolver = scopeAccessResolver;
    }

    /// <summary>
    /// Loads the current administrator's profile dossier, club memberships, custom fields, and concurrency token.
    /// </summary>
    public async Task<Result<AccountDossierDto>> Handle(
        GetAccountDossierQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var admin = await _adminRepository.GetWithRolesAsync(adminId, ct);
        if (admin is null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        var mapped = _mapper.Map<AdminResponse>(admin);
        var pref = await _sovereignRepository.GetPreferenceReadOnlyAsync(adminId, ct);
        var memberships = (await _sovereignRepository.GetClubMembershipsAsync(adminId, ct)) ?? [];
        var principalContext = _principalResolver is not null
            ? await _principalResolver.ResolveAsync(admin, memberships, ct)
            : await new AccountPrincipalContextResolver(
                _sovereignRepository,
                _idEncryption,
                _currentUser,
                _branchReader,
                _scopeAccessResolver
            ).ResolveAsync(admin, memberships, ct);

        var clubDtos = memberships
            .Select(m => new AccountClubMembershipDto(
                _idEncryption.Encrypt(m.MembershipId),
                _idEncryption.Encrypt(m.TenantId),
                m.TenantName,
                m.TenantSlug,
                m.EditionName,
                m.RoleTitle,
                m.IsPrimary,
                m.JoinedAtUtc
            ))
            .ToList();

        IReadOnlyList<SetupCustomFieldDto> customFields = [];
        if (_customFieldService is not null)
        {
            customFields = (
                await _customFieldService.GetFieldsForSetupAsync(
                    "identity.admin",
                    admin.Id,
                    admin.TenantId,
                    ct
                )
            ) ?? [];
        }

        var clubAffiliation =
            principalContext.PrincipalKind == "PlatformAdmin"
                ? principalContext.ControlPlaneLabel
                : (mapped.ClubAffiliation ?? principalContext.ActiveTenantName);

        return new AccountDossierDto(
            mapped.Id,
            admin.Username,
            admin.Email,
            admin.IsAccountActivated,
            admin.FirstName,
            admin.LastName,
            admin.PhoneNumber,
            admin.ProfileImageUrl,
            mapped.StaffCode,
            mapped.Bio,
            clubAffiliation,
            principalContext.ActiveBranchName,
            admin.IsAvailableForOperations,
            pref?.OperatingTimezone ?? "UTC",
            admin.CreatedAt,
            admin.LastLoginAt,
            clubDtos,
            customFields,
            admin.RowVersion,
            principalContext
        );
    }
}
