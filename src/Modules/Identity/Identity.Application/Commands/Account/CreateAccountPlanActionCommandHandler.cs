using System.Security.Cryptography;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Account;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command handler for <see cref="CreateAccountPlanActionCommand"/>.
/// </summary>
public sealed class CreateAccountPlanActionCommandHandler
    : IRequestHandler<CreateAccountPlanActionCommand, Result<AccountPlanDto>>
{
    private readonly ICurrentUser _currentUser;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ISender _sender;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="CreateAccountPlanActionCommandHandler"/>.
    /// </summary>
    public CreateAccountPlanActionCommandHandler(
        ICurrentUser currentUser,
        ISovereignAccountRepository sovereignRepository,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ISender sender,
        ILocalizer localizer
    )
    {
        _currentUser = currentUser;
        _sovereignRepository = sovereignRepository;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _sender = sender;
        _l = localizer;
    }

    /// <summary>
    /// Executes a plan workflow action such as rotating the support verification PIN.
    /// </summary>
    public async Task<Result<AccountPlanDto>> Handle(
        CreateAccountPlanActionCommand request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id is not Guid adminId)
            return Error.Unauthorized(ErrorCodes.Unauthorized, _l["auth.notAuthenticated"]);

        if (!_currentUser.TenantId.HasValue || _currentUser.TenantId.Value == Guid.Empty)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Platform Sovereign administrators do not hold a commercial SaaS tenant plan or tenant support escalation PIN."
            );
        }

        var p = request.Payload;
        if (string.Equals(p.ActionType, "RotateSupportPin", StringComparison.OrdinalIgnoreCase))
        {
            var secProfile = await _sovereignRepository.GetOrCreateSecurityProfileAsync(
                adminId,
                _currentUser.TenantId,
                ct
            );

            var pin = RandomNumberGenerator.GetInt32(100000, 1000000);
            secProfile.SupportVerificationPin = $"{pin / 1000:000}-{pin % 1000:000}";
            secProfile.SupportPinExpiresAtUtc = DateTime.UtcNow.AddMinutes(15);
            secProfile.AdvanceRowVersion();

            var conflict = await AccountConcurrencyHelper.SaveChangesOrConflictAsync(
                _unitOfWork,
                "Your security profile was modified by another session while rotating the support PIN.",
                ct
            );
            if (conflict is not null)
                return conflict;
        }

        await _auditService.LogSecurityEventAsync(
            "Account.PlanActionSubmitted",
            JsonSerializer.Serialize(
                new
                {
                    AdminId = adminId,
                    p.ActionType,
                    p.TargetCode,
                    p.Notes,
                }
            ),
            ct
        );

        return await _sender.Send(new GetAccountPlanQuery(), ct);
    }
}
