using Core.Application.Abstractions;
using Core.Application.Idempotency;

namespace Compliance.Application.Commands.Dsr;

/// <summary>
/// Command payload record used to execute state changes for review dsr command.
/// Contains fields such as DsrId, IsApproved, ReviewingAdminId, Resolution.
/// </summary>
public sealed record ReviewDsrCommand(
    Guid DsrId,
    bool IsApproved,
    Guid ReviewingAdminId,
    string? Resolution
) : ICommand, IRequireFeature, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Compliance.Enabled";

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "compliancedsr" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>ComplianceDsrController</c>.
    /// Only <see cref="Resolution"/> is a restriction candidate. <see cref="ReviewingAdminId"/>
    /// is deliberately EXCLUDED: <c>ComplianceDsrController.ReviewDsr</c> always constructs it
    /// from <c>currentUser.Id</c> (never from the request DTO), so it is a real non-empty Guid
    /// on every call -- marking it restricted would block this endpoint outright for any role
    /// with that field restricted, with no legitimate bypass. Known limitation: Resolution is
    /// unconditionally assigned by the handler (no <c>!= null</c> guard), so omitting it clears
    /// it rather than leaving it untouched -- same accepted trade-off already shipped on
    /// <c>UpdateAdminCommandHandler</c> and Waves 1-2.
    /// </summary>
    public string RestrictableResource => "compliancedsr";
}
