namespace Venue.Application.DTOs;

/// <summary>Authoritative closure interval (blackout, maintenance, exception) on the calendar.</summary>
public sealed record OperationsCalendarClosureResponse(
    string ResourceId,
    string ClosureType,
    DateTime StartUtc,
    DateTime EndUtc,
    string Reason,
    bool IsHardBlock
);
