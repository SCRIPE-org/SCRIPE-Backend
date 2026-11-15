using System.Security.Cryptography;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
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
public sealed class CreateQrSessionCommandHandler
    : IRequestHandler<CreateQrSessionCommand, Result<QrSessionCreatedResponse>>
{
    private readonly IQrLoginSessionRepository _sessionRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryptionService;
    private readonly ILogger<CreateQrSessionCommandHandler> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateQrSessionCommandHandler"/> class.
    /// </summary>
    public CreateQrSessionCommandHandler(
        IQrLoginSessionRepository sessionRepository,
        IIdentityUnitOfWork unitOfWork,
        IIdEncryptionService idEncryptionService,
        ILogger<CreateQrSessionCommandHandler> logger
    )
    {
        _sessionRepository = sessionRepository;
        _unitOfWork = unitOfWork;
        _idEncryptionService = idEncryptionService;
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
        // Generate cryptographically random session token (64 bytes, base64url)
        var tokenBytes = new byte[64];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(tokenBytes);
        var sessionToken = Convert
            .ToBase64String(tokenBytes)
            .Replace("+", "-")
            .Replace("/", "_")
            .TrimEnd('=');

        // Parse tenant ID if provided
        Guid? tenantId = null;
        if (
            !string.IsNullOrEmpty(request.TenantId)
            && Guid.TryParse(request.TenantId, out var parsed)
        )
            tenantId = parsed;

        var session = new QrLoginSession
        {
            Id = Guid.NewGuid(),
            SessionToken = sessionToken,
            Status = QrSessionStatus.Pending,
            InitiatorIp = request.IpAddress,
            InitiatorUserAgent = request.UserAgent,
            ExpiresAt = DateTime.UtcNow.AddMinutes(5),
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
