using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Handler for GetCurrentAdminQuery
/// </summary>
public sealed class GetCurrentAdminQueryHandler : IQueryHandler<GetCurrentAdminQuery, AdminResponse>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;

    public GetCurrentAdminQueryHandler(
        IAdminRepository adminRepository,
        ICurrentUser currentUser,
        IMapper mapper
    )
    {
        _adminRepository = adminRepository;
        _currentUser = currentUser;
        _mapper = mapper;
    }

    public async Task<Result<AdminResponse>> Handle(
        GetCurrentAdminQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id == null)
        {
            return Error.Unauthorized("Not authenticated");
        }

        var admin = await _adminRepository.GetWithRolesAsync(_currentUser.Id.Value, ct);
        if (admin == null)
        {
            return Error.NotFound("Admin not found");
        }

        return _mapper.Map<AdminResponse>(admin);
    }
}
