using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Identity.Application.DTOs.User;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.User;

/// <summary>
/// Handler for GetUserByIdQuery
/// </summary>
public sealed class GetUserByIdQueryHandler : IQueryHandler<GetUserByIdQuery, UserResponse>
{
    private readonly IUserRepository _userRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly IDataScopeService _dataScopeService;
    private readonly ILocalizer _l;

    public GetUserByIdQueryHandler(
        IUserRepository userRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        IDataScopeService dataScopeService,
        ILocalizer localizer
    )
    {
        _userRepository = userRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _dataScopeService = dataScopeService;
        _l = localizer;
    }

    public async Task<Result<UserResponse>> Handle(GetUserByIdQuery request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("user") }]
            );
        }

        var user = await _userRepository.GetByIdAsync(id, ct);
        if (user == null || user.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "users.view",
            ct
        );
        if (accessibleTenantIds != null)
        {
            if (!user.TenantId.HasValue || !accessibleTenantIds.Contains(user.TenantId.Value))
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
            }
        }

        return _mapper.Map<UserResponse>(user);
    }
}
