namespace API.Controllers;

/// <summary>
/// Result returned after a successful email image upload.
/// </summary>
/// <param name="Url">The public URL of the uploaded image.</param>
public sealed record UploadResult(string Url);
