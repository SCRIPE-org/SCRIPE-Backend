using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Account;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Handles <see cref="GetAccountColleaguesQuery"/> by searching real active operators
/// strictly inside the caller's tenant boundary (or platform scope for PlatformUsers).
/// </summary>
public sealed class GetAccountColleaguesQueryHandler
    : IRequestHandler<GetAccountColleaguesQuery, Result<IReadOnlyList<AccountColleagueOptionDto>>>
{
    private readonly ICurrentUser _currentUser;
    private readonly IUserRepository _userRepository;
    private readonly ISovereignAccountRepository _sovereignRepository;
    private readonly IIdEncryptionService _idEncryption;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAccountColleaguesQueryHandler"/>.
    /// </summary>
    public GetAccountColleaguesQueryHandler(
        ICurrentUser currentUser,
        IUserRepository userRepository,
        ISovereignAccountRepository sovereignRepository,
        IIdEncryptionService idEncryption
    )
    {
        _currentUser = currentUser;
        _userRepository = userRepository;
        _sovereignRepository = sovereignRepository;
        _idEncryption = idEncryption;
    }

    /// <summary>
    /// Searches real colleagues inside caller's tenancy boundary for delegation assignment.
    /// </summary>
    public async Task<Result<IReadOnlyList<AccountColleagueOptionDto>>> Handle(
        GetAccountColleaguesQuery request,
        CancellationToken cancellationToken
    )
    {
        if (!_currentUser.IsOperationalUser || _currentUser.Id is not Guid userId || userId == Guid.Empty)
        {
            return Error.Unauthorized(
                ErrorCodes.NotAuthenticated,
                "Operator authentication is required."
            );
        }

        var caller = await _userRepository.GetWithRolesAsync(userId, cancellationToken);
        if (caller is null || caller.IsDeleted || !caller.IsActive)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Operator not found.");
        }

        var platformScope = !caller.TenantId.HasValue || caller.TenantId.Value == Guid.Empty;
        var colleagues = await _sovereignRepository.SearchColleaguesAsync(
            caller.TenantId,
            platformScope,
            userId,
            request.Search,
            request.Limit,
            cancellationToken
        );

        var items = colleagues
            .Select(c =>
            {
                var fullName = $"{c.FirstName} {c.LastName}".Trim();
                if (string.IsNullOrWhiteSpace(fullName))
                {
                    fullName = c.Username;
                }

                var roleLabel =
                    c.UserRoles.Select(ar => ar.Role?.NameEn)
                        .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n))
                    ?? (c.IsSuperUser ? "Super User" : "Operator");

                return new AccountColleagueOptionDto(
                    UserId: _idEncryption.Encrypt(c.Id),
                    FullName: fullName,
                    Email: c.Email,
                    Username: c.Username,
                    RoleLabel: roleLabel,
                    IsSuperUser: c.IsSuperUser
                );
            })
            .ToList();

        return items;
    }
}
