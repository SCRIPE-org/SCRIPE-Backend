using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.DTOs;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Queries;

/// <summary>
/// Handler to fetch live progress metrics of an active or historical rewrap migration session.
/// </summary>
public sealed class GetMigrationSessionProgressQueryHandler
    : IRequestHandler<GetMigrationSessionProgressQuery, Result<MigrationSessionDto>>
{
    private readonly IMigrationSessionRepository _sessionRepo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;

    public GetMigrationSessionProgressQueryHandler(
        IMigrationSessionRepository sessionRepo,
        IIdEncryptionService idEncryption,
        ILocalizer localizer
    )
    {
        _sessionRepo = sessionRepo;
        _idEncryption = idEncryption;
        _l = localizer;
    }

    public async Task<Result<MigrationSessionDto>> Handle(
        GetMigrationSessionProgressQuery request,
        CancellationToken ct
    )
    {
        var sessionId = _idEncryption.TryDecrypt(request.SessionId);
        if (sessionId is null || sessionId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["customFields.invalidSessionId", "Invalid session identifier."]
            );
        }

        var session = await _sessionRepo.GetByIdAsync(sessionId.Value, ct);
        if (session is null)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["customFields.sessionNotFound", "Migration session not found."]
            );
        }

        var pct =
            session.TotalRecords > 0
                ? Math.Round((double)session.ProcessedRecords / session.TotalRecords * 100, 2)
                : 0.0;

        return new MigrationSessionDto(
            Id: _idEncryption.Encrypt(session.Id),
            FromPlatformKeyId: (uint)session.FromPlatformKeyId,
            ToPlatformKeyId: (uint)session.ToPlatformKeyId,
            FromTenantVersion: (ushort)session.FromTenantVersion,
            ToTenantVersion: (ushort)session.ToTenantVersion,
            TotalRecords: session.TotalRecords,
            ProcessedRecords: session.ProcessedRecords,
            FailedRecords: session.FailedRecords,
            Status: session.Status.ToString(),
            StartedAt: session.StartedAt,
            CompletedAt: session.CompletedAt,
            ErrorMessage: session.ErrorMessage,
            ProgressPercentage: pct
        );
    }
}
