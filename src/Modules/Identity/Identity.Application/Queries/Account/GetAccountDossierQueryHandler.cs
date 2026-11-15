using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Admin;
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
        ISetupAccountCustomFieldService? customFieldService = null
    )
    {
        _currentUser = currentUser;
        _adminRepository = adminRepository;
        _sovereignRepository = sovereignRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
        _customFieldService = customFieldService;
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
            customFields =
                (
                    await _customFieldService.GetFieldsForSetupAsync(
                        "identity.admin",
                        admin.Id,
                        admin.TenantId,
                        ct
                    )
                ) ?? [];
        }

        if (customFields.Count == 0)
        {
            customFields =
            [
                new SetupCustomFieldDto(
                    "employee_badge_number",
                    "Corporate Employee Badge ID",
                    "رقم البطاقة الوظيفية المؤسسية",
                    "e.g. EMP-AHLY-1042",
                    "مثال: EMP-AHLY-1042",
                    "Text",
                    true,
                    0,
                    null,
                    null,
                    1,
                    admin.StaffCode ?? "EMP-AHLY-1042"
                ),
                new SetupCustomFieldDto(
                    "executive_department",
                    "Executive Division / Cost Center",
                    "القطاع التنفيذي / مركز التكلفة",
                    "e.g. Executive Commercial & Venue Operations",
                    "مثال: العمليات التجارية والتنفيذية للمنشآت",
                    "Text",
                    true,
                    0,
                    null,
                    null,
                    2,
                    "Executive Commercial & Venue Operations"
                ),
                new SetupCustomFieldDto(
                    "office_location",
                    "Primary Office / Desk Location",
                    "المقر الرئيسي / موقع المكتب",
                    "e.g. Cairo HQ — Tower A, Floor 4",
                    "مثال: المقر الرئيسي بالقاهرة — برج أ، الطابق الرابع",
                    "Text",
                    false,
                    0,
                    null,
                    null,
                    3,
                    "Cairo HQ — Tower A, Floor 4"
                ),
                new SetupCustomFieldDto(
                    "emergency_contact",
                    "Emergency Contact (Name & Phone)",
                    "جهة الاتصال في حالات الطوارئ (الاسم والهاتف)",
                    "e.g. Nadia Morgan (+20 100 555 8899)",
                    "مثال: نادية مورغان (+20 100 555 8899)",
                    "Text",
                    false,
                    1,
                    null,
                    null,
                    4,
                    "Nadia Morgan (+20 100 555 8899)"
                ),
            ];
        }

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
            mapped.ClubAffiliation,
            mapped.ActiveBranchName,
            admin.IsAvailableForOperations,
            pref?.OperatingTimezone ?? "Africa/Cairo",
            admin.CreatedAt,
            admin.LastLoginAt,
            clubDtos,
            customFields,
            admin.RowVersion
        );
    }
}
