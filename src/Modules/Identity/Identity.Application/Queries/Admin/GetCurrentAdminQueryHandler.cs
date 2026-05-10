using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Handler for GetCurrentAdminQuery.
/// Caches the response for 30 seconds to avoid repeated heavy DB projections.
/// </summary>
public sealed class GetCurrentAdminQueryHandler : IQueryHandler<GetCurrentAdminQuery, AdminResponse>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly IMemoryCache _cache;

    public GetCurrentAdminQueryHandler(
        IAdminRepository adminRepository,
        ICurrentUser currentUser,
        IMapper mapper,
        ILocalizer localizer,
        IMemoryCache cache
    )
    {
        _adminRepository = adminRepository;
        _currentUser = currentUser;
        _mapper = mapper;
        _l = localizer;
        _cache = cache;
    }

    public async Task<Result<AdminResponse>> Handle(
        GetCurrentAdminQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id == null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["auth.notAuthenticated"]);
        }

        var cacheKey = $"admin:me:{_currentUser.Id}";

        if (_cache.TryGetValue(cacheKey, out AdminResponse? cached) && cached != null)
        {
            return cached;
        }

        var admin = await _adminRepository.GetWithRolesAsync(_currentUser.Id.Value, ct);
        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        var response = _mapper.Map<AdminResponse>(admin);

        // Inject restricted fields from current user's cached permissions
        var restrictedFields = _currentUser.RestrictedFields;
        if (restrictedFields != null && restrictedFields.Count > 0)
        {
            response = response with
            {
                RestrictedFields = new Dictionary<string, List<string>>(restrictedFields),
            };
        }

        _cache.Set(cacheKey, response, TimeSpan.FromSeconds(30));
        return response;
    }
}
