using AutoMapper;
using Identity.Application.DTOs.Permission;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// AutoMapper profile for Permission entity mappings.
/// Single Responsibility: Only handles Permission mappings.
/// </summary>
public class PermissionMappingProfile : Profile
{
    public PermissionMappingProfile()
    {
        // Permission -> PermissionResponse
        CreateMap<Permission, PermissionResponse>()
            .ForMember(d => d.Id, opt => opt.MapFrom<PermissionIdResolver>())
            .ForMember(d => d.Code, opt => opt.MapFrom(s => $"{s.Resource}.{s.Action}"));

        // Permission -> PermissionListResponse
        CreateMap<Permission, PermissionListResponse>()
            .ForMember(d => d.Id, opt => opt.MapFrom<PermissionIdResolver>())
            .ForMember(d => d.PermissionCode, opt => opt.MapFrom(s => $"{s.Resource}.{s.Action}"));

        // CreatePermissionRequest -> Permission
        CreateMap<CreatePermissionRequest, Permission>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.Resource, opt => opt.MapFrom(s => s.Resource.ToLowerInvariant()))
            .ForMember(d => d.Action, opt => opt.MapFrom(s => s.Action.ToLowerInvariant()));
    }
}
