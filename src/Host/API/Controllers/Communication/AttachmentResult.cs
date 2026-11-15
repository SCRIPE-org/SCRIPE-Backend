namespace API.Controllers;

/// <summary>
/// Result returned after a successful email attachment upload.
/// </summary>
/// <param name="FileName">The original uploaded file name.</param>
/// <param name="Size">The uploaded file size in bytes.</param>
/// <param name="Url">The public URL or download path for the uploaded attachment.</param>
/// <param name="ContentType">The MIME content type of the uploaded attachment.</param>
public sealed record AttachmentResult(string FileName, long Size, string Url, string ContentType);
