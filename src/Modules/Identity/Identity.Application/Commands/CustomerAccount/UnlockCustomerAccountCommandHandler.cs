using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Handler for <see cref="UnlockCustomerAccountCommand"/> — clears lockout counters within tenant data scope,
/// records a security audit trail entry, and emails the unlocked customer account.
/// </summary>
public sealed class UnlockCustomerAccountCommandHandler
    : IRequestHandler<UnlockCustomerAccountCommand, Result>
{
    private readonly ICustomerAccountRepository _customerAccountRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly ILocalizer _l;
    private readonly ICurrentUser? _currentUser;
    private readonly IAuditService? _auditService;
    private readonly IEmailSender? _emailSender;
    private readonly ILogger<UnlockCustomerAccountCommandHandler>? _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="UnlockCustomerAccountCommandHandler"/> class.
    /// </summary>
    public UnlockCustomerAccountCommandHandler(
        ICustomerAccountRepository customerAccountRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        ILocalizer localizer,
        ICurrentUser? currentUser = null,
        IAuditService? auditService = null,
        IEmailSender? emailSender = null,
        ILogger<UnlockCustomerAccountCommandHandler>? logger = null
    )
    {
        _customerAccountRepository = customerAccountRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _l = localizer;
        _currentUser = currentUser;
        _auditService = auditService;
        _emailSender = emailSender;
        _logger = logger;
    }

    /// <summary>
    /// Handles the customer account unlock operation.
    /// </summary>
    public async Task<Result> Handle(UnlockCustomerAccountCommand request, CancellationToken ct)
    {
        if (_currentUser?.IsImpersonating == true)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                _l["auth.impersonationWriteForbidden"]
            );
        }

        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("customerAccount") }]
            );
        }
        var id = idDecrypted.Value;

        var customerAccount = await _customerAccountRepository.GetByIdAsync(id, ct);
        if (customerAccount == null || customerAccount.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customerAccount"));
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "customer-accounts.unlock",
            ct
        );
        if (accessibleTenantIds != null && !accessibleTenantIds.Contains(customerAccount.TenantId))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("customerAccount"));
        }

        var normalizedReason = string.IsNullOrWhiteSpace(request.Reason)
            ? null
            : request.Reason.Trim();

        customerAccount.LockoutEnd = null;
        customerAccount.FailedLoginAttempts = 0;
        await _unitOfWork.SaveChangesAsync(ct);

        if (_auditService is not null)
        {
            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.CustomerAccountUnlockedByUser,
                JsonSerializer.Serialize(
                    new
                    {
                        TargetCustomerAccountId = customerAccount.Id,
                        TargetTenantId = customerAccount.TenantId,
                        ActorUserId = _currentUser?.Id,
                        Reason = normalizedReason,
                    }
                ),
                ct
            );
        }

        // Personal in-app notifications resolve operational user IDs. A customer ID may
        // match an unrelated user in the same tenant. Use the customer email directly.
        if (_emailSender is not null && !string.IsNullOrWhiteSpace(customerAccount.Email))
        {
            try
            {
                await _emailSender
                    .ForRole(EmailSenderRole.Security)
                    .SendEmailAsync(
                        customerAccount.Email,
                        "Your SCRIPE account lockout has been lifted",
                        "<p>An operator has unlocked your SCRIPE account. If you did not request this action, please contact your workspace operator immediately.</p>",
                        ct
                    );
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger?.LogWarning(
                    ex,
                    "Failed to dispatch unlock email for customer account {CustomerAccountId}.",
                    customerAccount.Id
                );
            }
        }

        return Result.Success();
    }
}
