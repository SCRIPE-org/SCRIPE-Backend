using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Core.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Replay and cryptographic hashing helpers for <see cref="CreateLeadCommandHandler"/>.
/// </summary>
public sealed partial class CreateLeadCommandHandler
{
    private async Task<Result<CrmLeadDto>> BuildReplayResponseAsync(
        CrmIdempotencyReceipt existingReceipt,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        if (!existingReceipt.TargetEntityId.HasValue)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var existingLead = await _leadRepository.GetByIdAsync(
            existingReceipt.TargetEntityId.Value,
            ct
        );
        if (existingLead == null || existingLead.IsDeleted)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var callerTeamIds = Array.Empty<Guid>();
        var canView = await _visibilityPolicy.CanViewRecordAsync(
            existingLead,
            tenantId,
            callerUserId,
            callerTeamIds,
            DateTime.UtcNow,
            CrmGrantEntityType.Lead,
            ct
        );

        if (!canView)
        {
            // Never leak existence of records caller cannot view
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        await _idempotencyStore.UpdateReplayAsync(existingReceipt.Id, DateTime.UtcNow, ct);

        var replayRestrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.leads",
            ct
        );
        return CrmLeadDtoMapper.MapToDto(
            existingLead,
            replayRestrictedFields,
            _idEncryption,
            isReplay: true
        );
    }

    private static string ComputePayloadHash(CreateLeadCommand request)
    {
        var canonical = new
        {
            Title = request.Title?.Trim(),
            FirstName = request.FirstName?.Trim(),
            LastName = request.LastName?.Trim(),
            SubmissionCompanyName = request.SubmissionCompanyName?.Trim(),
            SubmissionContactName = request.SubmissionContactName?.Trim(),
            CompanyName = request.CompanyName?.Trim(),
            Email = request.Email?.Trim().ToLowerInvariant(),
            SubmissionEmail = request.SubmissionEmail?.Trim().ToLowerInvariant(),
            Phone = request.Phone?.Trim(),
            SubmissionPhone = request.SubmissionPhone?.Trim(),
            SubmissionMessage = request.SubmissionMessage?.Trim(),
            Source = request.Source?.Trim(),
            SourceCode = request.SourceCode?.Trim(),
            SourceReference = request.SourceReference?.Trim(),
            request.EstimatedValue,
            Currency = request.Currency?.Trim().ToUpperInvariant(),
            Notes = request.Notes?.Trim(),
            request.AssignedTeamId,
            request.OwnerUserId,
            request.OwnerTeamId,
        };
        var json = JsonSerializer.Serialize(canonical);
        return ComputeSha256(json);
    }

    private static string ComputeSha256(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
