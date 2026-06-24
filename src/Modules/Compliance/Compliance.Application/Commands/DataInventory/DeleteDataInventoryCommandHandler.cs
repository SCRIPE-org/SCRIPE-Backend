using Compliance.Domain.Entities;
using Core.Application.Abstractions;
using Core.Application.Common;
using Compliance.Domain.Interfaces;

namespace Compliance.Application.Commands.DataInventory;

/// <summary>
/// Handles the execution of the <see cref="DeleteDataInventory"/> command.
/// </summary>
public sealed class DeleteDataInventoryCommandHandler(IComplianceUnitOfWork unitOfWork, IDataInventoryRepository repository) : IRequestHandler<DeleteDataInventoryCommand, Result>
{
    public async Task<Result> Handle(DeleteDataInventoryCommand request, CancellationToken cancellationToken)
    {

        var item = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (item == null)
            return Error.NotFound("NotFound", "Data inventory item not found");

        repository.Delete(item);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
