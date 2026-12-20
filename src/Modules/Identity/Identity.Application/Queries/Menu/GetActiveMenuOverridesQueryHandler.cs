using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.DTOs.Menu;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Executes read operations to resolve the <see cref="GetActiveMenuOverridesQuery"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetActiveMenuOverridesQueryHandler
    : IRequestHandler<GetActiveMenuOverridesQuery, Result<IReadOnlyList<MenuOverrideDto>>>
{
    private readonly ITenantMenuOverrideRepository _overrideRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    /// <summary>
    /// Initializes a new instance of <see cref="GetActiveMenuOverridesQueryHandler"/>.
    /// </summary>
    /// <param name="overrideRepository">Repository for resolving tenant and user menu overrides.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    public GetActiveMenuOverridesQueryHandler(
        ITenantMenuOverrideRepository overrideRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _overrideRepository = overrideRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Handles <see cref="GetActiveMenuOverridesQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public Task<Result<IReadOnlyList<MenuOverrideDto>>> Handle(
        GetActiveMenuOverridesQuery request,
        CancellationToken ct
    )
    {
        // Deferred runtime menu overrides (VETO-825-04 / F-SEC-003): return empty so stale
        // persisted rows (including legacy unscoped TenantId = NULL rows) are not surfaced.
        _ = request;
        _ = ct;
        _ = _overrideRepository;
        _ = _currentUser;
        _ = _idEncryption;
        return Task.FromResult(Result.Success<IReadOnlyList<MenuOverrideDto>>([]));
    }
}
