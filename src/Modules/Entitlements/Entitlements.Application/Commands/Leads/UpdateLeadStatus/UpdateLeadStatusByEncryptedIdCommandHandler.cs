using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Leads.UpdateLeadStatus;

/// <summary>Handler for UpdateLeadStatusByEncryptedIdCommand.</summary>
public sealed class UpdateLeadStatusByEncryptedIdCommandHandler
    : IRequestHandler<UpdateLeadStatusByEncryptedIdCommand, Result>
{
    private readonly IPlatformLeadRepository _leadRepository;
    private readonly IEntitlementsUnitOfWork _unitOfWork;
    private readonly IIdEncryptionService _idEncryption;

    public UpdateLeadStatusByEncryptedIdCommandHandler(
        IPlatformLeadRepository leadRepository,
        IEntitlementsUnitOfWork unitOfWork,
        IIdEncryptionService idEncryption)
    {
        _leadRepository = leadRepository;
        _unitOfWork = unitOfWork;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(UpdateLeadStatusByEncryptedIdCommand request, CancellationToken ct)
    {
        var rawId = _idEncryption.TryDecrypt(request.EncryptedLeadId);
        if (rawId == null)
            return Error.Validation("invalid_id", "Invalid lead ID.");

        var lead = await _leadRepository.GetByIdAsync(rawId.Value, ct);
        if (lead == null)
            return Error.NotFound("lead_not_found", "Lead not found.");

        lead.Status = request.NewStatus;
        lead.UpdatedAt = DateTime.UtcNow;

        if (!string.IsNullOrWhiteSpace(request.Notes))
            lead.Notes = request.Notes.Trim();

        if (request.NewStatus == LeadStatus.Converted)
            lead.ConvertedAt ??= DateTime.UtcNow;

        await _leadRepository.UpdateAsync(lead, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
