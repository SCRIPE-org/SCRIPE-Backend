using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Compliance.Application.Abstractions;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Commands;

using Entity = Compliance.Domain.Entities.Compliances;

/// <summary>
      /// Handler for CreateCompliancesCommand
      /// </summary>
public sealed class CreateCompliancesCommandHandler : ICommandHandler<CreateCompliancesCommand, string>
      {
      private readonly ICompliancesRepository _repository;
      private readonly IIdEncryptionService _idEncryption;
      private readonly IComplianceUnitOfWork _unitOfWork;
      private readonly ILocalizer _l;

      public CreateCompliancesCommandHandler(
      ICompliancesRepository repository,
      IIdEncryptionService idEncryption,
      IComplianceUnitOfWork unitOfWork,
      ILocalizer localizer
      )
      {
      _repository = repository;
      _idEncryption = idEncryption;
      _unitOfWork = unitOfWork;
      _l = localizer;
      }

      public async Task<Result<string>> Handle(CreateCompliancesCommand request, CancellationToken ct)
            {
            // Check name uniqueness
            if (await _repository.NameExistsAsync(request.Name, null, ct))
            {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("compliances"));
            }

            var entity = new Entity
            {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Description = request.Description,
            IsActive = true,
            };

            await _repository.AddAsync(entity, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            return _idEncryption.Encrypt(entity.Id);
            }
            }