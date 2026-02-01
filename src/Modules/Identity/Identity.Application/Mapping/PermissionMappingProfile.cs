using AutoMapper;
using Identity.Application.DTOs.Permission;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// AutoMapper profile for Permission entity mappings.
/// Uses ConstructUsing for record types (required by AutoMapper v16+).
/// </summary>
public class PermissionMappingProfile : Profile
{
    public PermissionMappingProfile()
    {
        // Permission -> PermissionResponse
        CreateMap<Permission, PermissionResponse>()
            .ConstructUsing(
                (src, ctx) =>
                    new PermissionResponse(
                        ctx.Mapper.Map<string>(src.Id),
                        src.Resource,
                        src.Action,
                        $"{src.Resource}.{src.Action}",
                        src.DefaultScope,
                        src.Description,
                        src.NameEn,
                        src.NameAr,
                        src.Category,
                        src.DisplayOrder
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<PermissionIdResolver>());

        // Permission -> PermissionListResponse
        CreateMap<Permission, PermissionListResponse>()
            .ConstructUsing(
                (src, ctx) =>
                    new PermissionListResponse(
                        ctx.Mapper.Map<string>(src.Id),
                        $"{src.Resource}.{src.Action}",
                        src.Description,
                        src.Category
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<PermissionIdResolver>());

        // CreatePermissionRequest -> Permission
        CreateMap<CreatePermissionRequest, Permission>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.Resource, opt => opt.MapFrom(s => s.Resource.ToLowerInvariant()))
            .ForMember(d => d.Action, opt => opt.MapFrom(s => s.Action.ToLowerInvariant()));
    }
}
