using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Creates a tenant-scoped role from a curated enterprise role template, clamping permissions
/// and per-action <c>RecordScope</c> values to the tenant's active Edition pool and caller ceiling.
/// </summary>
public sealed record CreateRoleFromTemplateCommand(
    string TemplateKey,
    string? NameEn = null,
    string? NameAr = null,
    string? Code = null,
    string? DescriptionEn = null,
    string? DescriptionAr = null,
    string? TenantId = null,
    int Priority = 0
)
    : ICommand<string>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand,
        ISovereignSudoProtectedCommand
{
    public string? StepUpToken { get; init; }
    public bool EnforceStrictStepUp => true;
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate =>
        ["Roles:", "Permissions:", "AuthorizedNavigation:"];
    public string RequiredFeatureName => "Identity.Roles.Enabled";
}
