using AutoMapper;
using Identity.Application.DTOs.User;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// AutoMapper profile for User entity mappings.
/// Uses ConstructUsing for record types (required by AutoMapper v16+).
/// </summary>
public class UserMappingProfile : Profile
{
    public UserMappingProfile()
    {
        // User -> UserResponse
        CreateMap<User, UserResponse>()
            .ConstructUsing(
                (src, ctx) =>
                    new UserResponse(
                        ctx.Mapper.Map<string>(src.Id),
                        src.Username,
                        src.FirstName,
                        src.LastName,
                        src.MiddleName,
                        src.Email,
                        src.IsEmailVerified,
                        src.PhoneNumber,
                        src.IsPhoneVerified,
                        src.BirthDate,
                        src.Gender,
                        src.ImagePath,
                        src.Country,
                        src.Government,
                        src.City,
                        src.IsActive,
                        src.LastLoginAt,
                        src.CreatedAt
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<UserIdResolver>());

        // User -> UserListResponse
        CreateMap<User, UserListResponse>()
            .ConstructUsing(
                (src, ctx) =>
                    new UserListResponse(
                        ctx.Mapper.Map<string>(src.Id),
                        src.Username,
                        src.FirstName,
                        src.LastName,
                        src.Email,
                        src.IsActive
                    )
            )
            .ForMember(d => d.Id, opt => opt.MapFrom<UserIdResolver>());

        // CreateUserRequest -> User
        CreateMap<CreateUserRequest, User>()
            .ForMember(d => d.Id, opt => opt.Ignore())
            .ForMember(d => d.PasswordHash, opt => opt.Ignore());
    }
}
