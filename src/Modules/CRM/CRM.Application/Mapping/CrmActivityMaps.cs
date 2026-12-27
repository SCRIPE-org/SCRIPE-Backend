using AstraFlow.Mapper;
using Core.Application.Abstractions;
using CRM.Application.DTOs.Activities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapping definitions for CRM Sales Activity models using AstraFlow 2.4.7 Roslyn generator.
/// Emits zero-reflection direct scalar property assignments with zero runtime allocation overhead.
/// </summary>
public static partial class CrmActivityMaps
{
    /// <summary>
    /// Maps a <see cref="CrmActivityModel"/> to an <see cref="ActivityResponse"/>.
    /// Supports extension method invocation: <c>model.ToResponse()</c> or method group <c>CrmActivityMaps.ToResponse</c>.
    /// </summary>
    [AstraGenerateMapping]
    public static partial ActivityResponse ToResponse(this CrmActivityModel model);

    /// <summary>
    /// Maps a <see cref="CrmActivityModel"/> to a compact <see cref="ActivityListResponse"/>.
    /// Supports extension method invocation: <c>model.ToListResponse()</c> or method group <c>CrmActivityMaps.ToListResponse</c>.
    /// </summary>
    [AstraGenerateMapping]
    public static partial ActivityListResponse ToListResponse(this CrmActivityModel model);

    /// <summary>
    /// Extension method to convert domain entity <see cref="CrmSalesActivity"/> into <see cref="CrmActivityModel"/>
    /// for zero-allocation compile-time generated mapping.
    /// </summary>
    public static CrmActivityModel ToModel(
        this CrmSalesActivity activity,
        IIdEncryptionService idEncryption,
        string? bodyText = null,
        string? workItemStatus = null
    )
    {
        if (activity is null)
            throw new ArgumentNullException(nameof(activity));

        var isComm =
            activity.ActivityKind == SalesActivityKind.CommunicationSent
            || activity.CommunicationRefId.HasValue;

        return new CrmActivityModel
        {
            ActivityId = idEncryption.Encrypt(activity.Id),
            LeadId = activity.LeadId.HasValue ? idEncryption.Encrypt(activity.LeadId.Value) : null,
            AccountId = activity.AccountId.HasValue
                ? idEncryption.Encrypt(activity.AccountId.Value)
                : null,
            OpportunityId = activity.OpportunityId.HasValue
                ? idEncryption.Encrypt(activity.OpportunityId.Value)
                : null,
            CanonicalContactId = activity.CanonicalContactId.HasValue
                ? idEncryption.Encrypt(activity.CanonicalContactId.Value)
                : null,
            ActivityKind = activity.ActivityKind.ToString(),
            Summary = activity.Summary,
            BodyText = bodyText ?? activity.BodyText,
            WorkItemRefId = activity.WorkItemRefId.HasValue
                ? idEncryption.Encrypt(activity.WorkItemRefId.Value)
                : null,
            WorkItemStatus = workItemStatus,
            CommunicationRefId = isComm
                ? idEncryption.Encrypt(activity.CommunicationRefId ?? activity.Id)
                : null,
            CommunicationDeliveryStatus = isComm ? "Sent" : null,
            ActorUserId = activity.ActorUserId.HasValue
                ? idEncryption.Encrypt(activity.ActorUserId.Value)
                : null,
            ActorDisplaySnapshot = activity.ActorDisplaySnapshot,
        };
    }

    /// <summary>
    /// Maps a <see cref="CrmSalesActivity"/> directly to an <see cref="ActivityResponse"/> via <see cref="ToModel"/>.
    /// </summary>
    public static ActivityResponse ToActivityResponse(
        this CrmSalesActivity activity,
        IIdEncryptionService idEncryption,
        string? bodyText = null,
        string? workItemStatus = null
    ) => activity.ToModel(idEncryption, bodyText, workItemStatus).ToResponse();

    /// <summary>
    /// Maps a <see cref="CrmSalesActivity"/> directly to an <see cref="ActivityListResponse"/> via <see cref="ToModel"/>.
    /// </summary>
    public static ActivityListResponse ToActivityListResponse(
        this CrmSalesActivity activity,
        IIdEncryptionService idEncryption,
        string? bodyText = null,
        string? workItemStatus = null
    ) => activity.ToModel(idEncryption, bodyText, workItemStatus).ToListResponse();
}
