using AutoMapper;
using Core.Application.Common;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries;

/// <summary>
      /// Handler for GetFeaturesQuery
      /// </summary>
public sealed class GetFeaturesQueryHandler
: IQueryHandler<GetFeaturesQuery, PagedResult<FeatureListResponse>>
      {
      private readonly IFeatureRepository _repository;
      private readonly IMapper _mapper;

      public GetFeaturesQueryHandler(
      IFeatureRepository repository,
      IMapper mapper
      )
      {
      _repository = repository;
      _mapper = mapper;
      }

      public async Task<Result<PagedResult<FeatureListResponse>>> Handle(
            GetFeaturesQuery request,
            CancellationToken ct
            )
            {
            var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            ct
            );

            var dtos = _mapper.Map<List<FeatureListResponse>>(items);
                  return new PagedResult<FeatureListResponse>(
                        dtos,
                        totalCount,
                        request.Page,
                        request.PageSize
                        );
                        }
                        }