using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.StaffDocuments;

public sealed record CreateStaffDocumentDownloadSessionCommand(string DocumentId)
    : ICommand<StaffDocumentDownloadSessionResponse>,
        IRequireFeature,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed record StaffDocumentDownloadSessionResponse(
    string SessionId,
    string DownloadUrl,
    DateTime ExpiresAt
);

public sealed class CreateStaffDocumentDownloadSessionCommandHandler
    : IRequestHandler<
        CreateStaffDocumentDownloadSessionCommand,
        Result<StaffDocumentDownloadSessionResponse>
    >
{
    private readonly IStaffDocumentRepository _documentRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDownloadService _downloadService;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public CreateStaffDocumentDownloadSessionCommandHandler(
        IStaffDocumentRepository documentRepository,
        IStaffMemberRepository staffRepository,
        IIdEncryptionService idEncryption,
        IDownloadService downloadService,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _documentRepository = documentRepository;
        _staffRepository = staffRepository;
        _idEncryption = idEncryption;
        _downloadService = downloadService;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<StaffDocumentDownloadSessionResponse>> Handle(
        CreateStaffDocumentDownloadSessionCommand command,
        CancellationToken ct
    )
    {
        var docId = _idEncryption.TryDecrypt(command.DocumentId);
        if (!docId.HasValue || docId == Guid.Empty)
        {
            return Error.Validation("InvalidId", "Invalid document ID.");
        }

        var doc = await _documentRepository.GetByIdAsync(docId.Value, ct);
        if (doc is null)
        {
            return Error.NotFound("DocumentNotFound", "Document not found.");
        }

        // Verify owning staff member is accessible within caller's tenant
        var staff = await _staffRepository.GetByIdAsync(doc.StaffMemberId, ct);
        if (staff is null)
        {
            return Error.NotFound("StaffNotFound", "Staff member not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            if (staff.TenantId != _currentUser.TenantId)
                return Error.Forbidden(
                    ErrorCodes.TenantAccessDenied,
                    "Cross-tenant access forbidden."
                );
        }
        else if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        if (
            !await HrmsBranchScopeHelper.CanAccessStaffBranchAsync(
                _scopeResolver,
                _currentUser,
                staff.HomeBranchId,
                ct,
                staff.TenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Access to this staff member's branch is not authorized."
            );
        }

        // Confidential documents require elevated sensitive/confidential permission
        if (doc.IsConfidential)
        {
            var canViewConfidential =
                _currentUser.IsSuperAdmin
                || _currentUser.HasPermission("employee-documents.view-confidential")
                || _currentUser.HasPermission("personal-records.view-sensitive");

            if (!canViewConfidential)
            {
                return Error.Forbidden(
                    "ConfidentialDocumentAccessDenied",
                    "You do not have permission to view or download confidential employee documents."
                );
            }
        }

        var expiration = TimeSpan.FromMinutes(10);
        var sessionId = await _downloadService.CreateDownloadSessionAsync(
            doc.DocumentMediaId,
            expiration,
            ct
        );
        var downloadUrl = $"/api/v1/downloads/session/{sessionId}";

        return Result.Success(
            new StaffDocumentDownloadSessionResponse(
                SessionId: sessionId,
                DownloadUrl: downloadUrl,
                ExpiresAt: DateTime.UtcNow.Add(expiration)
            )
        );
    }
}
