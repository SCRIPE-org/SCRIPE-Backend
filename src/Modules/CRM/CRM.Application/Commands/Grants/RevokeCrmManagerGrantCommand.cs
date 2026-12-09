using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Grants;

/// <summary>
/// Revokes an active CRM Manager Grant.
/// </summary>
public sealed record RevokeCrmManagerGrantCommand(string GrantId, string? IdempotencyKey = null)
    : ICommand<bool>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.ManagerGrants.Enabled";
    public string[] CachePrefixesToInvalidate => ["Crm:"];
}

public sealed class RevokeCrmManagerGrantCommandHandler
    : IRequestHandler<RevokeCrmManagerGrantCommand, Result<bool>>
{
    private readonly ICrmRecordManagerGrantRepository _grantRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public RevokeCrmManagerGrantCommandHandler(
        ICrmRecordManagerGrantRepository grantRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _grantRepository = grantRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<bool>> Handle(
        RevokeCrmManagerGrantCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Forbidden("CRM_TENANT_CONTEXT_REQUIRED", "A valid tenant context is required.");
        if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("crm.grants.manage"))
            return Error.Forbidden("CRM_FORBIDDEN", "Missing required permission: crm.grants.manage.");

        if (!CrmViewNarrowingComposer.TryResolveWireGuid(request.GrantId, _idEncryption, out var grantGuid))
            return Error.Validation("CRM_INVALID_GRANT_ID", "Invalid grant identifier.");

        var grant = await _grantRepository.GetByIdAsync(tenantId.Value, grantGuid, ct);
        if (grant is null || grant.RevokedAtUtc != null)
            return Error.NotFound("CRM_GRANT_NOT_FOUND", "Manager grant was not found.");

        grant.RevokedAtUtc = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(true);
    }
}
