using System.Security.Cryptography;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.QrLogin;

/// <summary>
/// Creates a new QR login session with a cryptographically random token.
/// No authentication required — this is the initiating device (desktop browser).
/// Session expires in 5 minutes.
/// </summary>
/// <remarks>
/// <c>TenantId</c> is an ENCRYPTED id supplied by the client and is decoded with
/// <see cref="IIdEncryptionService.TryDecrypt"/> — never <c>Guid.TryParse</c>. Empty/null means "platform"
/// (<c>TenantId == null</c>); a non-empty value that cannot be decrypted is a 422 failure (it is never silently
/// downgraded to a platform session). The approver's tenant must match this value
/// (see <see cref="ApproveQrSessionCommandHandler"/>).
/// </remarks>
public sealed class CreateQrSessionCommandHandler
    : IRequestHandler<CreateQrSessionCommand, Result<QrSessionCreatedResponse>>
{
    /// <summary>Lifetime of a QR login session.</summary>
    public static readonly TimeSpan SessionTtl = TimeSpan.FromMinutes(5);

    private readonly IQrLoginSessionRepository _sessionRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryptionService;
    private readonly ILocalizer _l;
    private readonly ILogger<CreateQrSessionCommandHandler> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateQrSessionCommandHandler"/> class.
    /// </summary>
    public CreateQrSessionCommandHandler(
        IQrLoginSessionRepository sessionRepository,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryptionService,
        ILocalizer localizer,
        ILogger<CreateQrSessionCommandHandler> logger
    )
    {
        _sessionRepository = sessionRepository;
        _unitOfWork = unitOfWork;
        _idEncryptionService = idEncryptionService;
        _l = localizer;
        _logger = logger;
    }

    /// <summary>
    /// Handles the create qr session operation.
    /// </summary>
    public async Task<Result<QrSessionCreatedResponse>> Handle(
        CreateQrSessionCommand request,
        CancellationToken ct
    )
    {
        // Tenant scope: encrypted id → Guid. Empty = platform; undecodable non-empty = 422.
        Guid? tenantId = null;
        if (!string.IsNullOrWhiteSpace(request.TenantId))
        {
            var decrypted = _idEncryptionService.TryDecrypt(request.TenantId);
            if (decrypted is null)
                return Result.Failure<QrSessionCreatedResponse>(
                    Error.Validation(ErrorCodes.InvalidId, _l["auth.invalidTenantId"])
                );

            if (decrypted != Guid.Empty)
                tenantId = decrypted;
        }

        // Generate cryptographically random session token (64 bytes, base64url)
        var tokenBytes = RandomNumberGenerator.GetBytes(64);
        var sessionToken = Convert
            .ToBase64String(tokenBytes)
            .Replace("+", "-")
            .Replace("/", "_")
            .TrimEnd('=');

        var session = new QrLoginSession
        {
            Id = Guid.NewGuid(),
            SessionToken = sessionToken,
            Status = QrSessionStatus.Pending,
            InitiatorIp = request.IpAddress,
            InitiatorUserAgent = request.UserAgent,
            ExpiresAt = DateTime.UtcNow.Add(SessionTtl),
            TenantId = tenantId,
        };

        await _sessionRepository.AddAsync(session, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        var encryptedSessionId = _idEncryptionService.Encrypt(session.Id);

        // Deep link URL for QR code
        var qrUrl = $"scripe://qr-login?token={sessionToken}";

        _logger.LogInformation("QR login session created: {SessionId}", session.Id);

        return new QrSessionCreatedResponse(
            SessionId: encryptedSessionId,
            SessionToken: sessionToken,
            QrUrl: qrUrl,
            ExpiresAt: session.ExpiresAt
        );
    }
}
