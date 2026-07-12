namespace PartyKernel.Application.DTOs;

/// <summary>
      /// ContactPoint list response DTO (used in paginated lists)
      /// </summary>
public sealed record ContactPointListResponse(
string Id,
string Type,
string Value,
bool IsPrimary
);