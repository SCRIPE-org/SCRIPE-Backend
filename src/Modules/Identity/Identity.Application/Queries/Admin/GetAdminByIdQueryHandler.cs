using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.Admin;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Handler for get admin by ID query
/// </summary>
public sealed class GetAdminByIdQueryHandler : IQueryHandler<GetAdminByIdQuery, AdminResponse>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;

    public GetAdminByIdQueryHandler(
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper
    )
    {
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
    }

    public async Task<Result<AdminResponse>> Handle(GetAdminByIdQuery request, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(request.EncryptedId);
        if (!id.HasValue)
        {
            return Error.NotFound("Admin not found");
        }

        var admin = await _adminRepository.GetWithRolesAsync(id.Value, ct);
        if (admin == null)
        {
            return Error.NotFound("Admin not found");
        }

        return _mapper.Map<AdminResponse>(admin);
    }
}
