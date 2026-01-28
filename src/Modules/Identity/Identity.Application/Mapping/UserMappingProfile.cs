using AutoMapper;
using Identity.Application.DTOs.User;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// AutoMapper profile for User entity mappings.
/// Single Responsibility: Only handles User mappings.
/// </summary>
public class UserMappingProfile : Profile
{
    public UserMappingProfile()
    {
        // User -> UserResponse
        CreateMap<User, UserResponse>()
            .ForMember(d => d.Id, opt => opt.MapFrom<UserIdResolver>())
            .ForMember(d => d.ImageUrl, opt => opt.MapFrom(s => s.ImagePath));

        // User -> UserListResponse
        CreateMap<User, UserListResponse>()
            .ForMember(d => d.Id, opt => opt.MapFrom<UserIdResolver>());

        // CreateUserRequest -> User
        CreateMap<CreateUserRequest, User>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.PasswordHash, opt => opt.Ignore());
    }
}
