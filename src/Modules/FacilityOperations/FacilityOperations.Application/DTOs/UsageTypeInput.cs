namespace FacilityOperations.Application.DTOs;

/// <summary>One usage type entry as supplied by a caller creating/updating a resource profile.</summary>
public sealed record UsageTypeInput(string Code, string Label);
