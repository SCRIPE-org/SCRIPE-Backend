using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.IdentityProvider;

/// <summary>
/// Data transfer object representing a enabled identity provider dto.
/// </summary>
public sealed record EnabledIdentityProviderDto(
    string Id,
    string Name,
    string Slug,
    string Protocol,
    string? IconUrl,
    string? ButtonColor,
    string? ButtonLabel,
    int DisplayOrder
);

/// <summary>
/// Query to fetch get enabled identity providers information.
/// </summary>
public sealed record GetEnabledIdentityProvidersQuery(
    Guid? TenantId,
    bool IsAdminFlow,
    string Mode = "inherit"
) : IQuery<Result<IReadOnlyList<EnabledIdentityProviderDto>>>;

/// <summary>
/// Handles the execution of the <see cref="GetEnabledIdentityProviders"/> query.
/// </summary>
public sealed class GetEnabledIdentityProvidersQueryHandler
    : IRequestHandler<GetEnabledIdentityProvidersQuery, Result<IReadOnlyList<EnabledIdentityProviderDto>>>
{
    private readonly IIdentityProviderRepository _idpRepository;
    private readonly IIdEncryptionService _idEncryption;

    public GetEnabledIdentityProvidersQueryHandler(
        IIdentityProviderRepository idpRepository,
        IIdEncryptionService idEncryption
    )
    {
        _idpRepository = idpRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<EnabledIdentityProviderDto>>> Handle(
        GetEnabledIdentityProvidersQuery request,
        CancellationToken ct
    )
    {
        var providers = request.IsAdminFlow
            ? await _idpRepository.GetEnabledForAdminsAsync(request.TenantId, request.Mode, ct)
            : await _idpRepository.GetEnabledForUsersAsync(request.TenantId, request.Mode, ct);

        var result = providers.Select(p => new EnabledIdentityProviderDto(
            Id: _idEncryption.Encrypt(p.Id),
            Name: p.Name,
            Slug: p.Slug,
            Protocol: p.Protocol,
            IconUrl: p.IconUrl,
            ButtonColor: p.ButtonColor,
            ButtonLabel: p.ButtonLabel,
            DisplayOrder: p.DisplayOrder
        )).ToList();

        return Result.Success<IReadOnlyList<EnabledIdentityProviderDto>>(result);
    }
}
