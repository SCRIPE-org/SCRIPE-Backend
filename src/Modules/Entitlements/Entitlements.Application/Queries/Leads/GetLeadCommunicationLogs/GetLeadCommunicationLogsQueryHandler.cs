using Core.Application.Abstractions;
using Core.Domain.Primitives;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs.Leads;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Leads.GetLeadCommunicationLogs;

/// <summary>Handler for GetLeadCommunicationLogsQuery. Retrieves and maps communication logs for a lead.</summary>
/// <summary>
/// Represents the GetLeadCommunicationLogsQueryHandler type.
/// </summary>
public sealed class GetLeadCommunicationLogsQueryHandler
    : IRequestHandler<GetLeadCommunicationLogsQuery, Result<IReadOnlyList<LeadCommunicationLogResponse>>>
{
    private readonly ILeadCommunicationLogRepository _repository;
    private readonly IIdEncryptionService _idEncryption;

    public GetLeadCommunicationLogsQueryHandler(
        ILeadCommunicationLogRepository repository,
        IIdEncryptionService idEncryption
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<IReadOnlyList<LeadCommunicationLogResponse>>> Handle(
        GetLeadCommunicationLogsQuery request,
        CancellationToken cancellationToken
    )
    {
        // Decrypt the encrypted LeadId
        var decrypted = _idEncryption.TryDecrypt(request.LeadId);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.Validation("Lead.InvalidId", "Invalid lead ID.");
        }
        var leadId = decrypted.Value;

        // Retrieve all logs for this lead
        var logs = await _repository.GetByLeadIdAsync(leadId, cancellationToken);

        // Map to response DTOs, encrypting the log IDs
        var response = (IReadOnlyList<LeadCommunicationLogResponse>)logs
            .Select(log =>
                new LeadCommunicationLogResponse(
                    Id: _idEncryption.Encrypt(log.Id),
                    Subject: log.Subject,
                    BodyHtml: log.BodyHtml,
                    BodyText: log.BodyText,
                    SentByAdminName: log.SentByAdminName,
                    SentAt: log.SentAt,
                    Status: log.Status.ToString(),
                    TemplateKey: log.TemplateKey,
                    RecipientEmail: log.RecipientEmail,
                    RecipientName: log.RecipientName
                )
            )
            .ToList();

        return Result<IReadOnlyList<LeadCommunicationLogResponse>>.Success(response);
    }
}
