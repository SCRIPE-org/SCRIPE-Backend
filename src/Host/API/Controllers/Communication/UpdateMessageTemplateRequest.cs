namespace API.Controllers;

/// <summary>
/// Request payload for updating an existing message template via <c>PUT /api/v1/message-templates/{id}</c>.
/// Omits the route <c>id</c> so <c>[ApiController]</c> model validation does not reject JSON bodies that only supply mutable template fields.
/// </summary>
public sealed record UpdateMessageTemplateRequest(
    string? Subject,
    string Body,
    bool IsActive,
    string? Description = null,
    string? PlaceholderSchema = null,
    string? DesignVariables = null,
    string? Category = null,
    string? Tags = null
)
{
    public byte[]? RowVersion { get; init; }
}
