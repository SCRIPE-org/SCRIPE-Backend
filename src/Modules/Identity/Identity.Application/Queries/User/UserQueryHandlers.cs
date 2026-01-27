using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.User;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.User;

/// <summary>
/// Handler for GetUsersQuery - paginated list of users
/// </summary>
public sealed class GetUsersQueryHandler
    : IQueryHandler<GetUsersQuery, PagedResult<UserListResponse>>
{
    private readonly IUserRepository _userRepository;
    private readonly IIdEncryptionService _idEncryption;

    public GetUsersQueryHandler(IUserRepository userRepository, IIdEncryptionService idEncryption)
    {
        _userRepository = userRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<UserListResponse>>> Handle(
        GetUsersQuery request,
        CancellationToken ct
    )
    {
        var users = await _userRepository.GetAllAsync(ct);
        var query = users.AsQueryable().Where(u => !u.IsDeleted);

        // Apply filters
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.ToLower();
            query = query.Where(u =>
                u.Username.ToLower().Contains(search)
                || (u.FirstName != null && u.FirstName.ToLower().Contains(search))
                || (u.LastName != null && u.LastName.ToLower().Contains(search))
                || (u.Email != null && u.Email.ToLower().Contains(search))
            );
        }

        if (request.IsActive.HasValue)
        {
            query = query.Where(u => u.IsActive == request.IsActive.Value);
        }

        var totalCount = query.Count();

        var items = query
            .OrderByDescending(u => u.CreatedAt)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToList();

        var dtos = items
            .Select(u => new UserListResponse(
                _idEncryption.Encrypt(u.Id),
                u.Username,
                u.FirstName,
                u.LastName,
                u.Email,
                u.IsActive
            ))
            .ToList();

        return new PagedResult<UserListResponse>(dtos, totalCount, request.Page, request.PageSize);
    }
}

/// <summary>
/// Handler for GetUserByIdQuery
/// </summary>
public sealed class GetUserByIdQueryHandler : IQueryHandler<GetUserByIdQuery, UserResponse>
{
    private readonly IUserRepository _userRepository;
    private readonly IIdEncryptionService _idEncryption;

    public GetUserByIdQueryHandler(
        IUserRepository userRepository,
        IIdEncryptionService idEncryption
    )
    {
        _userRepository = userRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<UserResponse>> Handle(GetUserByIdQuery request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid user ID");
        }

        var user = await _userRepository.GetByIdAsync(id, ct);
        if (user == null || user.IsDeleted)
        {
            return Error.NotFound("User not found");
        }

        return new UserResponse(
            _idEncryption.Encrypt(user.Id),
            user.Username,
            user.FirstName,
            user.LastName,
            user.MiddleName,
            user.Email,
            user.IsEmailVerified,
            user.PhoneNumber,
            user.IsPhoneVerified,
            user.BirthDate,
            user.Gender,
            user.ImagePath,
            user.Country,
            user.Government,
            user.City,
            user.IsActive,
            user.LastLoginAt,
            user.CreatedAt
        );
    }
}

/// <summary>
/// Handler for GetCurrentUserQuery - for authenticated users getting their own profile
/// </summary>
public sealed class GetCurrentUserQueryHandler : IQueryHandler<GetCurrentUserQuery, UserResponse>
{
    private readonly IUserRepository _userRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;

    public GetCurrentUserQueryHandler(
        IUserRepository userRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser
    )
    {
        _userRepository = userRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
    }

    public async Task<Result<UserResponse>> Handle(
        GetCurrentUserQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id == null)
        {
            return Error.Unauthorized("Not authenticated");
        }

        var user = await _userRepository.GetByIdAsync(_currentUser.Id.Value, ct);
        if (user == null || user.IsDeleted)
        {
            return Error.NotFound("User not found");
        }

        return new UserResponse(
            _idEncryption.Encrypt(user.Id),
            user.Username,
            user.FirstName,
            user.LastName,
            user.MiddleName,
            user.Email,
            user.IsEmailVerified,
            user.PhoneNumber,
            user.IsPhoneVerified,
            user.BirthDate,
            user.Gender,
            user.ImagePath,
            user.Country,
            user.Government,
            user.City,
            user.IsActive,
            user.LastLoginAt,
            user.CreatedAt
        );
    }
}
