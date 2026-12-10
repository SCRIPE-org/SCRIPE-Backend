using Core.Application.Common;
using Identity.Domain.Enums;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Target verification and caller authorization ceiling helpers for operational scope grants.
/// </summary>
public sealed partial class GrantOperationalScopeCommandHandler
{
    private Task<Error?> VerifyOperationalTargetAndCallerCeilingAsync(
        Guid tenantId,
        OperationalScopeTargetKind targetKind,
        Guid targetId,
        CancellationToken ct
    ) =>
        OperationalScopeAuthorizationHelper.VerifyCallerTargetCeilingAsync(
            _currentUser,
            _targetVerifiers,
            _scopeAccessResolver,
            tenantId,
            targetKind,
            targetId,
            allowMissingTargetWhenTenantWide: false,
            ct
        );
}
