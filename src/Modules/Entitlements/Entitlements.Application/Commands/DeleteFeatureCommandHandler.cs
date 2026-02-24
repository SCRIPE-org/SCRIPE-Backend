using Entitlements.Application.Abstractions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands;

/// <summary>
      /// Handler for DeleteFeatureCommand
      /// </summary>
public sealed class DeleteFeatureCommandHandler : ICommandHandler<DeleteFeatureCommand>
      {
      private readonly IFeatureRepository _repository;
      private readonly IIdEncryptionService _idEncryption;
      private readonly IEntitlementsUnitOfWork _unitOfWork;
      private readonly ILocalizer _l;

      public DeleteFeatureCommandHandler(
      IFeatureRepository repository,
      IIdEncryptionService idEncryption,
      IEntitlementsUnitOfWork unitOfWork,
      ILocalizer localizer
      )
      {
      _repository = repository;
      _idEncryption = idEncryption;
      _unitOfWork = unitOfWork;
      _l = localizer;
      }

      public async Task<Result> Handle(DeleteFeatureCommand request, CancellationToken ct)
            {
            var id = _idEncryption.Decrypt(request.Id);
            if (id == Guid.Empty)
            {
            return Error.NotFound(
            ErrorCodes.InvalidId,
            _l["entity.invalidId", new { entity = _l.Entity("feature") }]
            );
            }

            var entity = await _repository.GetByIdAsync(id, ct);
            if (entity == null || entity.IsDeleted)
            {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("feature"));
            }

            _repository.Delete(entity);
            await _unitOfWork.SaveChangesAsync(ct);

            return Result.Success();
            }
            }