namespace Core.Application.Abstractions;

/// <summary>
/// Renders message templates by loading from DB and replacing placeholders with actual values.
/// Uses Scriban template engine for conditionals, loops, filters, and nested objects.
/// Supports tenant-specific overrides (falls back to global templates).
/// </summary>
public interface ITemplateRenderer
{
    /// <summary>
    /// Render a template by key, replacing placeholders with provided data.
    /// Supports Scriban syntax: {{ if }}, {{ for }}, {{ value | filter }}, {{ obj.prop }}.
    /// Fallback chain: tenant-specific → global → throw.
    /// </summary>
    Task<RenderedMessage> RenderAsync(
        string key,
        string language,
        Dictionary<string, object> data,
        Guid? tenantId = null,
        CancellationToken ct = default
    );
}

/// <summary>
/// Result of rendering a message template.
/// </summary>
public sealed record RenderedMessage(string? Subject, string Body);
