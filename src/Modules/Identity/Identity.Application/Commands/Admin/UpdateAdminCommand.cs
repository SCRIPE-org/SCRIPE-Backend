using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Update admin command.
/// </summary>
public sealed record UpdateAdminCommand(
    string Id,
    string? FirstName,
    string? LastName,
    string? PhoneNumber,
    string? Email,
    string? Notes,
    bool? IsActive
) : ICommand, IWebhookEmitter, IInvalidatesCache, IHasRestrictableFields, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets or sets the optimistic concurrency token for the administrator record.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the cache key prefixes invalidated when an administrator is updated.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Admin:", "AccountDossier:", "AuthorizedNavigation:", "Permissions:"];

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "admin.updated";

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "admins" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>AdminsController</c>
    /// (lowercased controller name minus the "Controller" suffix; the controller carries no
    /// explicit <c>[Resource]</c> attribute). See
    /// <c>SCRIPE_FieldLevelSecurity_Write_Path_Finding.md</c> §4a.
    /// </summary>
    public string RestrictableResource => "admins";
}
