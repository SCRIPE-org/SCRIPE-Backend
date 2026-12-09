using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands.Recruitment;

// ═══════════════════════════════════════════════════════════════════════════
//  Create Document Download Session
// ═══════════════════════════════════════════════════════════════════════════

public sealed record CreateCandidateDocumentDownloadSessionCommand(
    string CandidateId,
    string DocumentId
)
    : ICommand<CandidateDocumentDownloadSessionResponse>,
        IRequireFeature,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class CreateCandidateDocumentDownloadSessionCommandHandler
    : IRequestHandler<
        CreateCandidateDocumentDownloadSessionCommand,
        Result<CandidateDocumentDownloadSessionResponse>
    >
{
    private readonly ICandidateRepository _candidateRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDownloadService _downloadService;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public CreateCandidateDocumentDownloadSessionCommandHandler(
        ICandidateRepository candidateRepository,
        IIdEncryptionService idEncryption,
        IDownloadService downloadService,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _candidateRepository = candidateRepository;
        _idEncryption = idEncryption;
        _downloadService = downloadService;
        _l = localizer;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<CandidateDocumentDownloadSessionResponse>> Handle(
        CreateCandidateDocumentDownloadSessionCommand request,
        CancellationToken ct
    )
    {
        var candidateId = _idEncryption.TryDecrypt(request.CandidateId);
        if (candidateId is null || candidateId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = "Candidate" }]
            );
        }

        var documentId = _idEncryption.TryDecrypt(request.DocumentId);
        if (documentId is null || documentId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = "Document" }]
            );
        }

        var candidate = await _candidateRepository.GetByIdAsync(candidateId.Value, ct);
        if (candidate == null || candidate.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
                _currentUser,
                candidate.TenantId
            );
            if (tenantError is not null)
            {
                return Error.Forbidden(tenantError.Code, tenantError.Message);
            }
        }
        else if (!_currentUser.IsSuperAdmin || _currentUser.IsPersonalAccessToken)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        if (
            !await HrmsBranchScopeHelper.CanAccessStaffBranchAsync(
                _scopeResolver,
                _currentUser,
                candidate.IntendedBranchId,
                ct,
                candidate.TenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Operational branch scope denies accessing this candidate."
            );
        }

        var doc = await _candidateRepository.GetDocumentByIdAsync(documentId.Value, ct);
        if (doc == null || doc.IsDeleted || doc.CandidateId != candidate.Id)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate document not found.");
        }

        var expiration = TimeSpan.FromMinutes(10);
        var sessionId = await _downloadService.CreateDownloadSessionAsync(
            doc.DocumentMediaId,
            expiration,
            ct
        );
        var downloadUrl = $"/api/v1/downloads/session/{sessionId}";

        return new CandidateDocumentDownloadSessionResponse(
            SessionId: sessionId,
            DownloadUrl: downloadUrl,
            ExpiresAt: DateTime.UtcNow.Add(expiration)
        );
    }
}

// ═══════════════════════════════════════════════════════════════════════════
//  Stream Authenticated Candidate Document Download
// ═══════════════════════════════════════════════════════════════════════════

public sealed record CandidateDocumentFileResponse(
    Stream Stream,
    string ContentType,
    string FileName
);

public sealed record GetCandidateDocumentFileQuery(string CandidateId, string DocumentId)
    : IQuery<Result<CandidateDocumentFileResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed class GetCandidateDocumentFileQueryHandler
    : IRequestHandler<GetCandidateDocumentFileQuery, Result<CandidateDocumentFileResponse>>
{
    private readonly ICandidateRepository _candidateRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDownloadService _downloadService;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetCandidateDocumentFileQueryHandler(
        ICandidateRepository candidateRepository,
        IIdEncryptionService idEncryption,
        IDownloadService downloadService,
        ILocalizer localizer,
        ICurrentUser currentUser,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _candidateRepository = candidateRepository;
        _idEncryption = idEncryption;
        _downloadService = downloadService;
        _l = localizer;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<CandidateDocumentFileResponse>> Handle(
        GetCandidateDocumentFileQuery request,
        CancellationToken ct
    )
    {
        var candidateId = _idEncryption.TryDecrypt(request.CandidateId);
        if (candidateId is null || candidateId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = "Candidate" }]
            );
        }

        var documentId = _idEncryption.TryDecrypt(request.DocumentId);
        if (documentId is null || documentId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = "Document" }]
            );
        }

        var candidate = await _candidateRepository.GetByIdAsync(candidateId.Value, ct);
        if (candidate == null || candidate.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate not found.");
        }

        if (_currentUser.TenantId.HasValue)
        {
            var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
                _currentUser,
                candidate.TenantId
            );
            if (tenantError is not null)
            {
                return Error.Forbidden(tenantError.Code, tenantError.Message);
            }
        }
        else if (!_currentUser.IsSuperAdmin || _currentUser.IsPersonalAccessToken)
        {
            return Error.Forbidden(ErrorCodes.TenantAccessDenied, "Cross-tenant access forbidden.");
        }

        if (
            !await HrmsBranchScopeHelper.CanAccessStaffBranchAsync(
                _scopeResolver,
                _currentUser,
                candidate.IntendedBranchId,
                ct,
                candidate.TenantId
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Operational branch scope denies accessing this candidate."
            );
        }

        var doc = await _candidateRepository.GetDocumentByIdAsync(documentId.Value, ct);
        if (doc == null || doc.IsDeleted || doc.CandidateId != candidate.Id)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate document not found.");
        }

        var info = await _downloadService.GetDownloadInfoAsync(doc.DocumentMediaId, ct);
        if (info is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate document file not found.");
        }

        var stream = await _downloadService.GetFileStreamAsync(doc.DocumentMediaId, ct: ct);
        if (stream is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Candidate document file stream not found.");
        }

        var fileName = string.IsNullOrWhiteSpace(doc.FileName) ? info.FileName : doc.FileName;
        var contentType = string.IsNullOrWhiteSpace(doc.MimeType) ? info.ContentType : doc.MimeType;

        return new CandidateDocumentFileResponse(stream, contentType, fileName);
    }
}
