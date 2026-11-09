using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Common;

/// <summary>
/// Represents PipelineCommandResolutionHelper in the CRM module.
/// </summary>
internal static class PipelineCommandResolutionHelper
{
    internal static Result<Guid> EnsureManageAccess(ICurrentUser currentUser)
    {
        var tenantId = currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden(
                "CRM_TENANT_CONTEXT_REQUIRED",
                "A valid tenant context is required."
            );
        }

        if (
            !currentUser.IsSystemProtectedAdmin
            && !currentUser.HasPermission("crm.pipelines.manage")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.pipelines.manage."
            );
        }

        return Result<Guid>.Success(tenantId.Value);
    }

    internal static async Task<CrmPipeline?> ResolvePipelineAsync(
        ICrmPipelineRepository pipelineRepository,
        IIdEncryptionService idEncryption,
        string idOrCode,
        CancellationToken ct
    )
    {
        var trimmed = idOrCode.Trim();
        var decryptedId = idEncryption.TryDecrypt(trimmed);
        if (decryptedId.HasValue && decryptedId.Value != Guid.Empty)
        {
            var byDecrypted =
                await pipelineRepository.GetByIdWithStagesTrackingAsync(decryptedId.Value, ct)
                ?? await pipelineRepository.GetByIdWithStagesAsync(decryptedId.Value, ct);
            if (byDecrypted is not null)
                return byDecrypted;
        }
        if (Guid.TryParse(trimmed, out var rawGuid))
        {
            var byGuid =
                await pipelineRepository.GetByIdWithStagesTrackingAsync(rawGuid, ct)
                ?? await pipelineRepository.GetByIdWithStagesAsync(rawGuid, ct);
            if (byGuid is not null)
                return byGuid;
        }

        var mappedCode = MapFrontendIdToCode(trimmed);
        return await pipelineRepository.GetByKeyWithStagesTrackingAsync(mappedCode, ct)
            ?? await pipelineRepository.GetByKeyWithStagesAsync(mappedCode, ct)
            ?? await pipelineRepository.GetByKeyWithStagesTrackingAsync(trimmed, ct)
            ?? await pipelineRepository.GetByKeyWithStagesAsync(trimmed, ct);
    }

    internal static Task<CrmPipeline?> ResolvePipelineFromListAsync(
        IIdEncryptionService idEncryption,
        IReadOnlyList<CrmPipeline> list,
        string idOrCode
    )
    {
        var trimmed = idOrCode.Trim();
        var decryptedId = idEncryption.TryDecrypt(trimmed);
        if (decryptedId.HasValue && decryptedId.Value != Guid.Empty)
        {
            var match = list.FirstOrDefault(p => p.Id == decryptedId.Value);
            if (match is not null)
                return Task.FromResult<CrmPipeline?>(match);
        }
        if (Guid.TryParse(trimmed, out var rawGuid))
        {
            var match = list.FirstOrDefault(p => p.Id == rawGuid);
            if (match is not null)
                return Task.FromResult<CrmPipeline?>(match);
        }

        var mappedCode = MapFrontendIdToCode(trimmed);
        var byCode = list.FirstOrDefault(p =>
            string.Equals(p.Key, mappedCode, StringComparison.OrdinalIgnoreCase)
            || string.Equals(p.Key, trimmed, StringComparison.OrdinalIgnoreCase)
        );
        return Task.FromResult(byCode);
    }

    internal static string MapFrontendIdToCode(string idOrCode) =>
        idOrCode switch
        {
            "wf-deal-default" => "default",
            "wf-deal-fast-track" => "deal.fast_track",
            "wf-deal-sponsorship" => "deal.sports_sponsorship",
            "wf-deal-academy-enrollment" => "deal.academy_enrollment",
            "wf-deal-venue-booking" => "deal.venue_block_booking",
            "wf-lead-default" => "lead.default",
            "wf-lead-2stage-fast" => "lead.two_stage",
            "wf-lead-custom-3stage" => "lead.three_stage_deal",
            "wf-lead-standalone-manual" => "lead.standalone_manual",
            _ => idOrCode,
        };
}
