using AutoMapper;
using Compliance.Application.DTOs;

namespace Compliance.Application.Mapping;

using Entity = Compliance.Domain.Entities.Compliances;

/// <summary>
      /// AutoMapper profile for Compliances entity mappings.
      ///
      /// MAPPING STRATEGY:
      /// - Entity → Response DTO: Used by Query Handlers (AutoMapper)
      /// - Request DTO → Entity: NOT used (Command Handlers use manual mapping for business logic)
      ///
      /// Uses ConstructUsing for record types (required by AutoMapper v16+).
      /// </summary>
public class CompliancesMappingProfile : Profile
{
public CompliancesMappingProfile()
{
// Entity -> CompliancesResponse
CreateMap<Entity, CompliancesResponse>()
      .ConstructUsing(
      (src, ctx) =>
      new CompliancesResponse(
      ctx.Mapper.Map<string>(src.Id),
            src.Name,
            src.Description,
            src.IsActive,
            src.CreatedAt,
            src.ModifiedAt
            )
            )
            .ForAllMembers(opt => opt.Ignore());

            // Entity -> CompliancesListResponse
            CreateMap<Entity, CompliancesListResponse>()
                  .ConstructUsing(
                  (src, ctx) =>
                  new CompliancesListResponse(
                  ctx.Mapper.Map<string>(src.Id),
                        src.Name,
                        src.Description,
                        src.IsActive,
                        src.CreatedAt
                        )
                        )
                        .ForAllMembers(opt => opt.Ignore());
                        }
                        }