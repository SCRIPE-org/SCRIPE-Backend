namespace API.Controllers;

/// <summary>
/// Request payload for rendering a message template preview with sample data.
/// </summary>
/// <param name="Subject">Optional subject template string.</param>
/// <param name="Body">The Scriban message body template.</param>
/// <param name="SampleData">Optional dictionary of sample variables for rendering.</param>
public sealed record PreviewTemplateRequest(
    string? Subject,
    string Body,
    Dictionary<string, object>? SampleData
);
