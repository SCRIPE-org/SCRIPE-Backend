
using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Domain.Interfaces;
using Entitlements.Application.Queries.Leads.GetLeadActivity;

namespace Entitlements.Application.Queries.Leads.GetLeadActivity;

/// <summary>Returns the ordered activity timeline for a specific lead.</summary>
/// <summary>
/// Represents the GetLeadActivityQuery type.
/// </summary>
public sealed record GetLeadActivityQuery(string EncryptedLeadId)
    : IQuery<Result<IReadOnlyList<LeadActivityResponse>>>;

/// <summary>
/// Executes read operations to resolve the <see cref="GetLeadActivity"/> query.
/// Fetches target data views from the database repositories, mapping output fields to clean responses.
/// </summary>
public sealed class GetLeadActivityQueryHandler
    : IRequestHandler<GetLeadActivityQuery, Result<IReadOnlyList<LeadActivityResponse>>>
{
    private readonly IPlatformLeadRepository _leadRepository;
    private readonly ILeadActivityRepository _activityRepository;
    private readonly IIdEncryptionService _idEncryption;

    public GetLeadActivityQueryHandler(
        IPlatformLeadRepository leadRepository,
        ILeadActivityRepository activityRepository,
        IIdEncryptionService idEncryption)
    {
        _leadRepository = leadRepository;
        _activityRepository = activityRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<LeadActivityResponse>>> Handle(
        GetLeadActivityQuery request, CancellationToken ct)
    {
        var leadId = _idEncryption.TryDecrypt(request.EncryptedLeadId);
        if (leadId == null)
            return Error.Validation("invalid_id", "Invalid lead ID.");

        // Verify lead exists
        var lead = await _leadRepository.GetByIdAsync(leadId.Value, ct);
        if (lead == null)
            return Error.NotFound("lead_not_found", "Lead not found.");

        var activities = await _activityRepository.GetByLeadIdAsync(leadId.Value, ct);

        var response = activities.Select(a => new LeadActivityResponse(
            Id: _idEncryption.Encrypt(a.Id),
            Type: a.Type,
            Summary: a.Summary,
            Note: a.Note,
            FromStatus: a.FromStatus,
            ToStatus: a.ToStatus,
            ActorAdminId: a.ActorAdminId,
            ActorName: a.ActorName,
            OccurredAt: a.OccurredAt
        )).ToList();

        return Result.Success<IReadOnlyList<LeadActivityResponse>>(response.AsReadOnly());
    }
}
