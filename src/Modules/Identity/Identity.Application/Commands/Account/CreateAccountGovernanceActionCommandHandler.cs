using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command handler for <see cref="CreateAccountGovernanceActionCommand"/>.
/// </summary>
public sealed class CreateAccountGovernanceActionCommandHandler
    : IRequestHandler<CreateAccountGovernanceActionCommand, Result<AccountDelegationItemDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="CreateAccountGovernanceActionCommandHandler"/>.
    /// </summary>
    public CreateAccountGovernanceActionCommandHandler(
        ICurrentUser currentUser,
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        IAuditService auditService,
        ILocalizer localizer
    )
    {
        _currentUser = currentUser;
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _auditService = auditService;
        _l = localizer;
    }

    /// <summary>
    /// Handles creation of an account governance action such as a timed authority delegation.
    /// </summary>
    public async Task<Result<AccountDelegationItemDto>> Handle(
        CreateAccountGovernanceActionCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        var p = request.Payload;
        var starts = p.StartsAtUtc ?? DateTime.UtcNow;
        var ends = p.EndsAtUtc ?? DateTime.UtcNow.AddDays(7);
        var perms = p.Permissions?.ToList() ?? ["venue.bookings.read", "crm.leads.read"];

        var delegation = new AdminDelegation
        {
            Id = Guid.NewGuid(),
            PrincipalAdminId = adminId,
            DelegateAdminId = adminId,
            DelegateDisplayName = p.TargetDelegateEmailOrId ?? "Designated Deputy Admin",
            TenantId = _currentUser.TenantId,
            DelegationType = string.IsNullOrWhiteSpace(p.ActionType)
                ? "VacationActingAs"
                : p.ActionType,
            GrantedScopesJson = JsonSerializer.Serialize(perms),
            StartsAtUtc = starts,
            ExpiresAtUtc = ends,
            Justification = p.Justification ?? "Scheduled Vacation / Out-of-Office Delegation",
        };

        await _sovereignRepository.AddDelegationAsync(delegation, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogSecurityEventAsync(
            "Account.DelegationCreated",
            JsonSerializer.Serialize(
                new
                {
                    AdminId = adminId,
                    DelegationId = delegation.Id,
                    ActionType = p.ActionType,
                }
            ),
            ct
        );

        var grantorName =
            await _sovereignRepository.ResolveAdminDisplayNameAsync(adminId, ct) ?? "Grantor Admin";

        return new AccountDelegationItemDto(
            _idEncryption.Encrypt(delegation.Id),
            _idEncryption.Encrypt(adminId),
            grantorName,
            _idEncryption.Encrypt(delegation.DelegateAdminId),
            delegation.DelegateDisplayName,
            perms,
            starts,
            ends,
            "Active",
            delegation.Justification
        );
    }
}
