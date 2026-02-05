using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.User;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.User;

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
