using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.User;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.User;

/// <summary>
/// Handler for GetUsersQuery - paginated list of users with tenant filtering
/// </summary>
public sealed class GetUsersQueryHandler
    : IQueryHandler<GetUsersQuery, PagedResult<UserListResponse>>
{
    private readonly IUserRepository _userRepository;
    private readonly IDataScopeService _dataScopeService;
    private readonly IMapper _mapper;

    public GetUsersQueryHandler(
        IUserRepository userRepository,
        IDataScopeService dataScopeService,
        IMapper mapper)
    {
        _userRepository = userRepository;
        _dataScopeService = dataScopeService;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<UserListResponse>>> Handle(
        GetUsersQuery request,
        CancellationToken ct
    )
    {
        // Get accessible tenant IDs based on user's data scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("users.view", ct);

        var (items, totalCount) = await _userRepository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.IsActive,
            accessibleTenantIds,
            ct
        );

        var dtos = _mapper.Map<List<UserListResponse>>(items);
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
    private readonly IMapper _mapper;
    private readonly IDataScopeService _dataScopeService;

    public GetUserByIdQueryHandler(
        IUserRepository userRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        IDataScopeService dataScopeService
    )
    {
        _userRepository = userRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _dataScopeService = dataScopeService;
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

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("users.view", ct);
        if (accessibleTenantIds != null)
        {
            if (!user.TenantId.HasValue || !accessibleTenantIds.Contains(user.TenantId.Value))
            {
                return Error.NotFound("User not found");
            }
        }

        return _mapper.Map<UserResponse>(user);
    }
}



/// <summary>
/// Handler for GetCurrentUserQuery - for authenticated users getting their own profile
/// </summary>
public sealed class GetCurrentUserQueryHandler : IQueryHandler<GetCurrentUserQuery, UserResponse>
{
    private readonly IUserRepository _userRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;

    public GetCurrentUserQueryHandler(
        IUserRepository userRepository,
        ICurrentUser currentUser,
        IMapper mapper
    )
    {
        _userRepository = userRepository;
        _currentUser = currentUser;
        _mapper = mapper;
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

        return _mapper.Map<UserResponse>(user);
    }
}
