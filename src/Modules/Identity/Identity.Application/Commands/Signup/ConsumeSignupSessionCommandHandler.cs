using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Signup;

/// <summary>
/// Handles ConsumeSignupSessionCommand — atomically consumes a completed SignupSession
/// and issues JWT credentials to the client.
///
/// Single-use enforcement (G16): uses AtomicConsumeAsync which executes a conditional
/// SQL UPDATE in one round-trip, preventing any concurrent duplicate-consume race.
///
/// Returns "already_consumed" error if the ref has already been used (409).
/// Rejects invalid references, unavailable owners and incomplete authentication before commit.
/// </summary>
public sealed class ConsumeSignupSessionCommandHandler
    : IRequestHandler<ConsumeSignupSessionCommand, Result<SignupCompleteResult>>
{
    private readonly ISignupSessionRepository _sessions;
    private readonly IUserRepository _userRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILogger<ConsumeSignupSessionCommandHandler> _logger;
    private readonly ISessionIssuerService _sessionIssuerService;
    private readonly ISignupTenantScope _tenantScope;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConsumeSignupSessionCommandHandler"/> class.
    /// </summary>
    public ConsumeSignupSessionCommandHandler(
        ISignupSessionRepository sessions,
        IUserRepository userRepository,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption,
        ILogger<ConsumeSignupSessionCommandHandler> logger,
        ISignupTenantScope tenantScope,
        ISessionIssuerService sessionIssuerService
    )
    {
        _sessions = sessions;
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
        _logger = logger;
        _sessionIssuerService = sessionIssuerService;
        _tenantScope = tenantScope;
    }

    /// <summary>
    /// Handles the consume signup session operation.
    /// </summary>
    public async Task<Result<SignupCompleteResult>> Handle(
        ConsumeSignupSessionCommand request,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(request.SignupRef))
            return InvalidSession();

        var existing = await _sessions.GetByRefAsync(request.SignupRef, ct);
        if (
            existing is null
            || existing.IsDeleted
            || !existing.IsActive
            || existing.Id == Guid.Empty
            || !string.Equals(existing.Ref, request.SignupRef, StringComparison.Ordinal)
            || existing.TenantId is not Guid tenantId
            || tenantId == Guid.Empty
            || string.IsNullOrWhiteSpace(existing.Email)
        )
            return InvalidSession();

        if (existing.Status == SignupSessionStatus.Consumed || existing.UsedAt.HasValue)
            return AlreadyConsumed();

        if (existing.ExpiresAt <= DateTime.UtcNow)
            return InvalidSession();

        if (existing.Status != SignupSessionStatus.Active)
        {
            return Error.Validation(
                "session_not_ready",
                $"Signup session is in status '{existing.Status}' — cannot complete yet. Please wait a moment and try again."
            );
        }

        // The request is anonymous. Only the persisted session supplies the tenant.
        using var scope = _tenantScope.TryEnter(existing);
        if (scope is null)
            return InvalidSession();

        // The optional idempotency key cannot be the only transaction boundary.
        var result = await _unitOfWork.ExecuteInTransactionAsync<Result<SignupCompleteResult>>(
            tx => CompleteAsync(request, existing, tenantId, tx),
            ct
        );
        if (result.IsSuccess)
            _logger.LogInformation("Completed signup for tenant {TenantId}", tenantId);
        return result;
    }

    private static Error InvalidSession() =>
        Error.NotFound(
            "session_not_found",
            "This signup link is invalid or has expired. Please start a new signup."
        );

    private static Error AlreadyConsumed() =>
        Error.Conflict(
            "already_consumed",
            "This signup session has already been used. Please log in with your credentials."
        );

    private async Task<Result<SignupCompleteResult>> CompleteAsync(
        ConsumeSignupSessionCommand request,
        SignupSession existing,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var owner = await _userRepository.GetProtectedUserAsync(tenantId, ct);
        if (
            owner is null
            || owner.TenantId != tenantId
            || !owner.IsProtected
            || owner.Id == Guid.Empty
        )
            return InvalidSession();

        var user = await _userRepository.GetWithRolesAsync(owner.Id, ct);
        if (
            user is null
            || user.Id != owner.Id
            || user.TenantId != tenantId
            || !user.IsProtected
            || !user.IsActive
            || user.IsDeleted
            || !user.IsAccountActivated
            || user.LockoutEnd > DateTime.UtcNow
            || !string.Equals(user.Email, existing.Email, StringComparison.OrdinalIgnoreCase)
            || user.Tenant is not { IsActive: true, IsDeleted: false, IsSuspended: false }
            || user.Tenant.Id != tenantId
            || HybridMfaPolicy.RequiresSecondFactor(user, trustIdpMfa: false, mfaSatisfied: false)
        )
            return InvalidSession();

        var consumed = await _sessions.AtomicConsumeAsync(request.SignupRef, ct);
        if (consumed is null)
            return AlreadyConsumed();

        if (
            consumed.Id != existing.Id
            || consumed.TenantId != tenantId
            || consumed.IsDeleted
            || !consumed.IsActive
            || consumed.Status != SignupSessionStatus.Consumed
            || !consumed.UsedAt.HasValue
            || consumed.UsedAt >= consumed.ExpiresAt
            || !string.Equals(consumed.Ref, request.SignupRef, StringComparison.Ordinal)
            || !string.Equals(consumed.Email, existing.Email, StringComparison.OrdinalIgnoreCase)
        )
            return InvalidSession();

        var issued = await _sessionIssuerService.IssueUserSessionAsync(
            new UserSessionIssueRequest(
                User: user,
                PreloadedUserWithRoles: user,
                StaySignedIn: false,
                DeviceInfo: request.DeviceInfo,
                IpAddress: request.IpAddress,
                CheckPasswordExpiry: false,
                RecordLoginActivity: true,
                CommitUnitOfWork: false
            ),
            ct
        );
        if (issued.IsFailure)
            return Result.Failure<SignupCompleteResult>(issued.Error);

        var tokens = issued.Value.Tokens;
        if (
            issued.Value.UsedPendingTicketChallenge
            || tokens.Requires2FA
            || string.IsNullOrWhiteSpace(tokens.AccessToken)
            || string.IsNullOrWhiteSpace(tokens.RefreshToken)
        )
            return Error.Conflict(
                "incomplete_session",
                "Unable to complete signup. Please sign in to continue."
            );

        return new SignupCompleteResult(
            AccessToken: tokens.AccessToken,
            RefreshToken: tokens.RefreshToken,
            ExpiresAt: tokens.ExpiresAt,
            TenantId: _idEncryption.Encrypt(tenantId),
            TenantCode: user.Tenant.Code ?? tenantId.ToString(),
            TenantName: string.Empty,
            RedirectUrl: "/",
            UserProfile: tokens.UserProfile,
            RequireMfaEnrollment: tokens.RequireMfaEnrollment
        );
    }
}
