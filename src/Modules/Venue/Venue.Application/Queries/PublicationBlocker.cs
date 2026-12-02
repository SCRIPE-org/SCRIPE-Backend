namespace Venue.Application.Queries;

/// <summary>One unmet Slice A publication prerequisite, with a stable code and a human message.</summary>
public sealed record PublicationBlocker(string Code, string Message);
