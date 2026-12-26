using AstraFlow.Mediator;
using Contacts.Application.Abstractions;
using Contacts.Application.DTOs;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Contacts.Application.Queries;

public sealed class GetContactIdentityAuditQueryHandler
    : IRequestHandler<GetContactIdentityAuditQuery, Result<ContactIdentityAuditResponse>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IContactIdentityAuditReader _auditReader;
    private readonly ILocalizer _localizer;

    public GetContactIdentityAuditQueryHandler(
        ICurrentUser currentUser,
        IContactIdentityAuditReader auditReader,
        ILocalizer localizer
    )
    {
        _currentUser = currentUser;
        _auditReader = auditReader;
        _localizer = localizer;
    }

    public async Task<Result<ContactIdentityAuditResponse>> Handle(
        GetContactIdentityAuditQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.TenantId.HasValue || _currentUser.TenantId.Value == Guid.Empty)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var summary = await _auditReader.GetForTenantAsync(_currentUser.TenantId.Value, ct);
        return summary;
    }
}
