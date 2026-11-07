namespace CRM.Application.DTOs.Catalogs;
/// <summary>
/// Represents CrmWorkflowSystemFieldDto in the CRM module.
/// </summary>

public sealed record CrmWorkflowSystemFieldDto(
    string Key,
    string LabelEn,
    string LabelAr,
    string EntityType,
    string DataType
);
