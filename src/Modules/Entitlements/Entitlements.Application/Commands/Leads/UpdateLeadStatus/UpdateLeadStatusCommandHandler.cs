using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Commands.Leads.UpdateLeadStatus;

/// <summary>Handler for UpdateLeadStatusCommand.</summary>
public sealed class UpdateLeadStatusCommandHandler
    : IRequestHandler<UpdateLeadStatusCommand, Result>
{
    private readonly IPlatformLeadRepository _leadRepository;
    private readonly IEntitlementsUnitOfWork _unitOfWork;

    public UpdateLeadStatusCommandHandler(
        IPlatformLeadRepository leadRepository,
        IEntitlementsUnitOfWork unitOfWork)
    {
        _leadRepository = leadRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(UpdateLeadStatusCommand request, CancellationToken ct)
    {
        var lead = await _leadRepository.GetByIdAsync(request.LeadId, ct);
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
