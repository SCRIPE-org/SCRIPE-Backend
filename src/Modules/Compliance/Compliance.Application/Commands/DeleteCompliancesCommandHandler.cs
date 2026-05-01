using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Compliance.Application.Abstractions;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Commands;

/// <summary>
      /// Handler for DeleteCompliancesCommand
      /// </summary>
public sealed class DeleteCompliancesCommandHandler : ICommandHandler<DeleteCompliancesCommand>
      {
      private readonly ICompliancesRepository _repository;
      private readonly IIdEncryptionService _idEncryption;
      private readonly IComplianceUnitOfWork _unitOfWork;
      private readonly ILocalizer _l;

      public DeleteCompliancesCommandHandler(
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

      public async Task<Result> Handle(DeleteCompliancesCommand request, CancellationToken ct)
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

            _repository.Delete(entity);
            await _unitOfWork.SaveChangesAsync(ct);

            return Result.Success();
            }
            }