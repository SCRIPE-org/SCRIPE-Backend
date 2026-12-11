namespace Core.Application.Documents;

/// <summary>
/// Rendered binary document file returned synchronously from render engines or generation services.
/// </summary>
public sealed record GeneratedDocumentFile(byte[] Content, string ContentType, string FileName);
