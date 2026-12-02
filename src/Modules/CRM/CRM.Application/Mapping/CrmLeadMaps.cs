using AstraFlow.Mapper;
using CRM.Application.DTOs.Leads;
using CRM.Domain.Entities;

namespace CRM.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapping definitions for CRM Lead models using AstraFlow 2.4.7 Roslyn generator.
/// Emits zero-reflection direct scalar property assignments with zero runtime allocation overhead.
/// </summary>
public static partial class CrmLeadMaps
{
    /// <summary>
    /// Maps a <see cref="CrmLeadModel"/> to a <see cref="LeadResponse"/>.
    /// Supports extension method invocation: <c>model.ToResponse()</c> or method group <c>CrmLeadMaps.ToResponse</c>.
    /// </summary>
    [AstraGenerateMapping]
    public static partial LeadResponse ToResponse(this CrmLeadModel model);

    /// <summary>
    /// Maps a <see cref="CrmLeadModel"/> to a compact <see cref="LeadListResponse"/>.
    /// Supports extension method invocation: <c>model.ToListResponse()</c> or method group <c>CrmLeadMaps.ToListResponse</c>.
    /// </summary>
    [AstraGenerateMapping]
    public static partial LeadListResponse ToListResponse(this CrmLeadModel model);

    /// <summary>
    /// Extension method to convert domain entity <see cref="CrmLead"/> into <see cref="CrmLeadModel"/>
    /// for zero-allocation compile-time generated mapping.
    /// </summary>
    public static CrmLeadModel ToModel(this CrmLead entity)
    {
        if (entity is null)
            throw new ArgumentNullException(nameof(entity));

        return new CrmLeadModel
        {
            Id = entity.Id.ToString("D"),
            Title = entity.Title,
            FirstName = entity.FirstName,
            LastName = entity.LastName,
            FullName = $"{entity.FirstName} {entity.LastName}".Trim(),
            CompanyName = entity.CompanyName,
            Email = entity.Email,
            Phone = entity.Phone,
            Status = entity.Status.ToString(),
            Source = entity.Source,
            EstimatedValue = entity.EstimatedValue ?? 0m,
            Currency = entity.Currency ?? "SAR",
            Notes = entity.Notes,
            StageKey = entity.StageKey ?? "lead.new",
            CreatedAt = entity.CreatedAt,
        };
    }

    /// <summary>
    /// Maps a <see cref="CrmLead"/> domain entity directly to a <see cref="LeadResponse"/> via <see cref="ToModel"/>.
    /// </summary>
    public static LeadResponse ToLeadResponse(this CrmLead entity) => entity.ToModel().ToResponse();

    /// <summary>
    /// Maps a <see cref="CrmLead"/> domain entity directly to a <see cref="LeadListResponse"/> via <see cref="ToModel"/>.
    /// </summary>
    public static LeadListResponse ToLeadListResponse(this CrmLead entity) =>
        entity.ToModel().ToListResponse();
}
