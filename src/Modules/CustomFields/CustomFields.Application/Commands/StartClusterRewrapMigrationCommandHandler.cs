using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handles <see cref="StartClusterRewrapMigrationCommand"/> to initiate or resume
/// a cluster-wide cryptographic rewrap migration session across all tenants.
/// </summary>
public sealed class StartClusterRewrapMigrationCommandHandler
    : IRequestHandler<StartClusterRewrapMigrationCommand, Result<MigrationSessionDto>>
{
    private readonly IMigrationSessionRepository _sessionRepo;
    private readonly IKeyManagementProvider _keyProvider;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="StartClusterRewrapMigrationCommandHandler"/>.
    /// </summary>
    public StartClusterRewrapMigrationCommandHandler(
        IMigrationSessionRepository sessionRepo,
        IKeyManagementProvider keyProvider,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _sessionRepo = sessionRepo;
        _keyProvider = keyProvider;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    /// <summary>
    /// Executes the cluster rewrap initiation or resumes an existing active platform migration session.
    /// </summary>
    /// <param name="request">Command parameters containing target platform key ID and throttle settings.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Status DTO representing the active cluster migration session.</returns>
    public async Task<Result<MigrationSessionDto>> Handle(
        StartClusterRewrapMigrationCommand request,
        CancellationToken ct
    )
    {
        if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l[
                    "customFields.clusterRewrapSuperAdminOnly",
                    "Cluster-wide rewrap migration requires Platform SuperAdmin privileges."
                ]
            );
        }

        var activeSession = await _sessionRepo.GetActivePlatformSessionAsync(ct);
        if (activeSession is null)
        {
            var targetPlatformKeyId = request.TargetPlatformKeyId ?? _keyProvider.GetActiveKeyId();
            var fromPlatformKeyId = targetPlatformKeyId > 1 ? targetPlatformKeyId - 1 : 1;

            activeSession = new CustomFieldMigrationSession
            {
                TenantId = null,
                TenantCode = "__platform__",
                FromPlatformKeyId = fromPlatformKeyId,
                ToPlatformKeyId = targetPlatformKeyId,
                FromTenantVersion = 1,
                ToTenantVersion = 1,
                Status = MigrationSessionStatus.Pending,
                StartedAt = DateTime.UtcNow,
            };

            await _sessionRepo.AddAsync(activeSession, ct);
            await _unitOfWork.SaveChangesAsync(ct);
        }

        var pct =
            activeSession.TotalRecords > 0
                ? Math.Round(
                    (double)activeSession.ProcessedRecords / activeSession.TotalRecords * 100,
                    2
                )
                : 0.0;

        return new MigrationSessionDto(
            Id: _idEncryption.Encrypt(activeSession.Id),
            FromPlatformKeyId: (uint)activeSession.FromPlatformKeyId,
            ToPlatformKeyId: (uint)activeSession.ToPlatformKeyId,
            FromTenantVersion: (ushort)activeSession.FromTenantVersion,
            ToTenantVersion: (ushort)activeSession.ToTenantVersion,
            TotalRecords: activeSession.TotalRecords,
            ProcessedRecords: activeSession.ProcessedRecords,
            FailedRecords: activeSession.FailedRecords,
            Status: activeSession.Status.ToString(),
            StartedAt: activeSession.StartedAt,
            CompletedAt: activeSession.CompletedAt,
            ErrorMessage: activeSession.ErrorMessage,
            ProgressPercentage: pct
        );
    }
}
