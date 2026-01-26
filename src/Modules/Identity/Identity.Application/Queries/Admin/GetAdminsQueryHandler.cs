using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Handler for get admins query
/// </summary>
public sealed class GetAdminsQueryHandler
    : IQueryHandler<GetAdminsQuery, PagedResult<AdminListResponse>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IMapper _mapper;
    private readonly IIdEncryptionService _idEncryption;

    public GetAdminsQueryHandler(
        IAdminRepository adminRepository,
        IMapper mapper,
        IIdEncryptionService idEncryption
    )
    {
        _adminRepository = adminRepository;
        _mapper = mapper;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<AdminListResponse>>> Handle(
        GetAdminsQuery request,
        CancellationToken ct
    )
    {
        var admins = await _adminRepository.GetAllAsync(ct);

        var query = admins.AsQueryable();

        if (!string.IsNullOrEmpty(request.Search))
        {
            var search = request.Search.ToLower();
            query = query.Where(a =>
                a.Username.ToLower().Contains(search)
                || (a.FirstName != null && a.FirstName.ToLower().Contains(search))
                || (a.LastName != null && a.LastName.ToLower().Contains(search))
                || (a.Email != null && a.Email.ToLower().Contains(search))
            );
        }

        if (request.IsActive.HasValue)
        {
            query = query.Where(a => a.IsActive == request.IsActive.Value);
        }

        var totalCount = query.Count();
        var items = query
            .OrderByDescending(a => a.CreatedAt)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToList();

        var dtos = items
            .Select(a => new AdminListResponse(
                Id: _idEncryption.Encrypt(a.Id),
                Username: a.Username,
                FirstName: a.FirstName,
                LastName: a.LastName,
                Email: a.Email,
                IsActive: a.IsActive,
                LastLoginAt: a.LastLoginAt
            ))
            .ToList();

        return new PagedResult<AdminListResponse>(dtos, totalCount, request.Page, request.PageSize);
    }
}
