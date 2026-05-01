using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Compliance.Application.DTOs;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Queries;

/// <summary>
      /// Handler for GetCompliancesByIdQuery
      /// </summary>
public sealed class GetCompliancesByIdQueryHandler
: IQueryHandler<GetCompliancesByIdQuery, CompliancesResponse>
      {
      private readonly ICompliancesRepository _repository;
      private readonly IIdEncryptionService _idEncryption;
      private readonly IMapper _mapper;
      private readonly ILocalizer _l;

      public GetCompliancesByIdQueryHandler(
      ICompliancesRepository repository,
      IIdEncryptionService idEncryption,
      IMapper mapper,
      ILocalizer localizer
      )
      {
      _repository = repository;
      _idEncryption = idEncryption;
      _mapper = mapper;
      _l = localizer;
      }

      public async Task<Result<CompliancesResponse>> Handle(
            GetCompliancesByIdQuery request,
            CancellationToken ct
            )
            {
            var id = _idEncryption.Decrypt(request.Id);
            if (id == Guid.Empty)
            {
            return Error.NotFound(
            ErrorCodes.InvalidId,
            _l["entity.invalidId", new { entity = _l.Entity("compliances") }]
            );
            }

            var entity = await _repository.GetByIdAsync(id, ct);
            if (entity == null || entity.IsDeleted)
            {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("compliances"));
            }

            return _mapper.Map<CompliancesResponse>(entity);
                  }
                  }