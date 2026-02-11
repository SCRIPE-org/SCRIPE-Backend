using Core.Application.Messaging;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Query to get all page definitions for the menu href picker.
/// </summary>
public sealed record GetPageDefinitionsQuery() : IQuery<IReadOnlyList<PageDefinitionResponse>>;

/// <summary>
/// Response DTO for page definitions.
/// </summary>
public sealed record PageDefinitionResponse(
    Guid Id,
    string Href,
    string LabelEn,
    string LabelAr,
    string? Resource,
    string? Icon,
    int Order
);
