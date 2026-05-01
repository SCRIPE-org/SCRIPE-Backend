using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Compliance.Application.Abstractions;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Commands;

/// <summary>
      /// Handler for UpdateCompliancesCommand
      /// </summary>
public sealed class UpdateCompliancesCommandHandler : ICommandHandler<UpdateCompliancesCommand>
      {
      private readonly ICompliancesRepository _repository;
      private readonly IIdEncryptionService _idEncryption;
      private readonly IComplianceUnitOfWork _unitOfWork;
      private readonly ILocalizer _l;

      public UpdateCompliancesCommandHandler(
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

      public async Task<Result> Handle(UpdateCompliancesCommand request, CancellationToken ct)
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

            // Check name uniqueness (exclude current entity)
            if (await _repository.NameExistsAsync(request.Name, id, ct))
            {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("compliances"));
            }

            entity.Name = request.Name;
            entity.Description = request.Description;
            entity.IsActive = request.IsActive;

            await _unitOfWork.SaveChangesAsync(ct);
            return Result.Success();
            }
            }