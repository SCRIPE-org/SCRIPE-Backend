using AutoMapper;
using Core.Application.Common;
using Core.Application.Messaging;
using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Queries;

/// <summary>
      /// Handler for GetCompliancesQuery
      /// </summary>
public sealed class GetCompliancesQueryHandler
: IQueryHandler<GetCompliancesQuery, PagedResult<CompliancesListResponse>>
      {
      private readonly ICompliancesRepository _repository;
      private readonly IMapper _mapper;

      public GetCompliancesQueryHandler(
      ICompliancesRepository repository,
      IMapper mapper
      )
      {
      _repository = repository;
      _mapper = mapper;
      }

      public async Task<Result<PagedResult<CompliancesListResponse>>> Handle(
            GetCompliancesQuery request,
            CancellationToken ct
            )
            {
            var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            ct
            );

            var dtos = _mapper.Map<List<CompliancesListResponse>>(items);
                  return new PagedResult<CompliancesListResponse>(
                        dtos,
                        totalCount,
                        request.Page,
                        request.PageSize
                        );
                        }
                        }