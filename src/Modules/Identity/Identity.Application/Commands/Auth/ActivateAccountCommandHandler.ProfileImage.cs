using Core.Application.Abstractions;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Profile avatar ingestion and URL sanitization helpers for <see cref="ActivateAccountCommandHandler"/>.
/// </summary>
public sealed partial class ActivateAccountCommandHandler
{
    private async Task ApplyProfileImageAsync(
        Domain.Entities.Admin admin,
        string? requestedProfileImageUrl,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(requestedProfileImageUrl))
        {
            if (requestedProfileImageUrl != null)
            {
                admin.ProfileImageUrl = null;
            }
            return;
        }

        var rawImage = requestedProfileImageUrl.Trim();
        if (IsSafeRasterDataUrl(rawImage))
        {
            if (_imageService == null)
            {
                admin.ProfileImageUrl = null;
                return;
            }

            try
            {
                var commaIdx = rawImage.IndexOf(',');
                var base64Data = commaIdx >= 0 ? rawImage[(commaIdx + 1)..] : rawImage;
                var bytes = Convert.FromBase64String(base64Data);
                using var stream = new MemoryStream(bytes);

                var imageUrl = await _imageService.ProcessAndSaveAsync(
                    stream,
                    $"{admin.Username}.png",
                    admin.Username,
                    "profile-image",
                    256,
                    2 * 1024 * 1024,
                    ct
                );
                admin.ProfileImageUrl = imageUrl;

                if (_mediaFileRegistrar != null)
                {
                    await _mediaFileRegistrar.RegisterAsync(
                        new MediaFileRegistration(
                            Name: admin.Username,
                            FileName: Path.GetFileName(imageUrl.Split('?')[0]),
                            ContentType: "image/webp",
                            Size: bytes.Length,
                            StoragePath: imageUrl,
                            PublicUrl: imageUrl,
                            TenantId: admin.TenantId
                        ),
                        ct
                    );
                }
            }
            catch
            {
                admin.ProfileImageUrl = null;
            }

            return;
        }

        admin.ProfileImageUrl =
            rawImage.Length <= 500
            && rawImage.StartsWith("/api/files/", StringComparison.Ordinal)
            && !rawImage.Contains("..", StringComparison.Ordinal)
            && !rawImage.Any(char.IsWhiteSpace)
                ? rawImage
                : null;
    }

    private static bool IsSafeRasterDataUrl(string value) =>
        value.StartsWith("data:image/png;base64,", StringComparison.OrdinalIgnoreCase)
        || value.StartsWith("data:image/jpeg;base64,", StringComparison.OrdinalIgnoreCase)
        || value.StartsWith("data:image/jpg;base64,", StringComparison.OrdinalIgnoreCase)
        || value.StartsWith("data:image/webp;base64,", StringComparison.OrdinalIgnoreCase);
}
