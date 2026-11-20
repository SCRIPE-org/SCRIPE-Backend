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
    public async Task<Result<IReadOnlyList<MenuOverrideDto>>> Handle(
        GetActiveMenuOverridesQuery request,
        CancellationToken ct
    )
    {
        var adminTenantId = _currentUser.ContextTenantId ?? _currentUser.ClaimTenantId;

        // Simple 2-level query: personal (User) + organization (Tenant)
        var overrides = await _overrideRepository.GetResolvedOverridesAsync(
            _currentUser.Id,
            adminTenantId,
            ct
        );

        var dtos = overrides
            .Select(o => new MenuOverrideDto(
                _idEncryption.Encrypt(o.Id),
                _idEncryption.Encrypt(o.MenuItemId),
                o.TenantId.HasValue ? _idEncryption.Encrypt(o.TenantId.Value) : null,
                o.AdminId.HasValue ? _idEncryption.Encrypt(o.AdminId.Value) : null,
                o.Scope.ToString(),
                o.NameEnOverride,
                o.NameArOverride,
                o.OrderOverride,
                o.ParentMenuItemIdOverride.HasValue
                    ? _idEncryption.Encrypt(o.ParentMenuItemIdOverride.Value)
                    : null,
                o.IsHidden,
                o.CreatedAt
            ))
            .ToList();

        return dtos;
    }
}
