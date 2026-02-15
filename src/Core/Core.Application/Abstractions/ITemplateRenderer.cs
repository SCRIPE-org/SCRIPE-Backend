namespace Core.Application.Abstractions;

/// <summary>
/// Renders message templates by loading from DB and replacing {{placeholders}} with actual values.
/// Supports tenant-specific overrides (falls back to global templates).
/// </summary>
public interface ITemplateRenderer
{
    /// <summary>
    /// Render a template by key, replacing placeholders with provided data.
    /// Fallback chain: tenant-specific → global → throw.
    /// </summary>
    Task<RenderedMessage> RenderAsync(
        string key,
        string language,
        Dictionary<string, string> data,
        Guid? tenantId = null,
        CancellationToken ct = default
    );
}

/// <summary>
/// Result of rendering a message template.
/// </summary>
public sealed record RenderedMessage(string? Subject, string Body);
