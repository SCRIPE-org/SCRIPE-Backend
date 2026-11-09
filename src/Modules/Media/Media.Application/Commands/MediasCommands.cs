using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Media.Application.Commands;

/// <summary>
/// Create a new medias
/// </summary>
public sealed record CreateMediasCommand(string Name, string? Description)
    : ICommand<string>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Medias:"];
    public string RequiredFeatureName => "Media.Enabled";
}

/// <summary>
/// Update an existing medias
/// </summary>
public sealed record UpdateMediasCommand(string Id, string Name, string? Description, bool IsActive)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IHasRestrictableFields,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
    public string[] CachePrefixesToInvalidate => ["Medias:"];
    public string RequiredFeatureName => "Media.Enabled";

    /// <summary>
    /// FLS write-path enforcement resource key -- matches the "medias" key
    /// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>MediasController</c>. Known
    /// limitation: <see cref="Description"/> is unconditionally assigned by the handler (no
    /// <c>!= null</c> guard), so omitting it clears it rather than leaving it untouched -- same
    /// accepted trade-off established across update command handlers.
    /// </summary>
    public string RestrictableResource => "medias";
}

/// <summary>
/// Delete a medias (soft delete)
/// </summary>
public sealed record DeleteMediasCommand(string Id)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Medias:"];
    public string RequiredFeatureName => "Media.Enabled";
}
