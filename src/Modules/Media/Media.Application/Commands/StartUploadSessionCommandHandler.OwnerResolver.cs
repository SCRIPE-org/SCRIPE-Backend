using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Media.Domain.Entities;

namespace Media.Application.Commands;

/// <summary>
/// Represents the StartUploadSessionCommandHandler type.
/// </summary>
public sealed partial class StartUploadSessionCommandHandler
{
    /// <summary>
    /// Encapsulates the resolved owner entity reference or any validation or authorization error encountered during resolution.
    /// </summary>
    /// <param name="Owner">The resolved and authorized <see cref="MediaFileOwner"/> instance, or null if the upload is an unassociated library asset.</param>
    /// <param name="Failure">The validation or authorization error encountered during owner resolution, or null if resolution succeeded.</param>
    private readonly record struct ResolvedOwner(MediaFileOwner? Owner, Error? Failure);

    /// <summary>
    /// Resolves and authorizes the optional owner entity pair specified in the chunked upload session request.
    /// </summary>
    /// <remarks>
    /// If both the entity type key and entity identifier are omitted, the upload is treated as a general library asset.
    /// If only one half of the pair is provided, the request is rejected because partial ownership cannot be safely inferred.
    /// For specified owners, this method confirms that the entity type is registered in <see cref="IEntityTypeRegistry"/>,
    /// verifies that the current caller possesses update permission for the target resource, decrypts and validates
    /// the entity identifier, and confirms that the record exists within the current tenant scope.
    /// </remarks>
    /// <param name="request">The incoming start upload session command containing optional owner parameters.</param>
    /// <param name="tenantId">The identifier of the active tenant scope.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A <see cref="ResolvedOwner"/> containing either the authorized owner or a descriptive failure error.</returns>
    private async Task<ResolvedOwner> ResolveOwnerAsync(
        StartUploadSessionCommand request,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var hasType = !string.IsNullOrWhiteSpace(request.OwnerEntityTypeKey);
        var hasId = !string.IsNullOrWhiteSpace(request.OwnerEntityId);

        // Neither half: a library-style session with no owning domain entity.
        // No registry lookup, permission check, or existence query is required.
        if (!hasType && !hasId)
        {
            return new ResolvedOwner(null, null);
        }

        // Exactly one half: reject to avoid silently creating an unowned asset when the caller intended an attachment.
        if (hasType != hasId)
        {
            var missingField = hasType ? "ownerEntityId" : "ownerEntityTypeKey";
            return new ResolvedOwner(
                null,
                Error.Validation(
                    ErrorCodes.Required,
                    l["validation.required", new { field = missingField }]
                )
            );
        }

        var entityType = entityTypes.Get(request.OwnerEntityTypeKey!);
        if (entityType is null)
        {
            return new ResolvedOwner(
                null,
                Error.Validation(
                    ErrorCodes.InvalidFormat,
                    l["customFields.unknownEntityType", new { key = request.OwnerEntityTypeKey! }]
                )
            );
        }

        var ownerUpdatePermission = $"{entityType.PermissionResource}.update";
        if (
            permissionCatalog is not null
            && tenantId != Guid.Empty
            && !await permissionCatalog.IsPermissionFeatureEnabledAsync(
                ownerUpdatePermission,
                featureChecker,
                tenantId,
                ct
            )
        )
        {
            return new ResolvedOwner(
                null,
                Error.Forbidden(ErrorCodes.Forbidden, l["auth.forbidden"])
            );
        }

        if (!currentUser.HasPermission(ownerUpdatePermission))
        {
            return new ResolvedOwner(
                null,
                Error.Forbidden(ErrorCodes.Forbidden, l["auth.forbidden"])
            );
        }

        var decrypted = idEncryption.TryDecrypt(request.OwnerEntityId!);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return new ResolvedOwner(
                null,
                Error.NotFound(ErrorCodes.InvalidId, l["customFields.values.invalidOwnerId"])
            );
        }

        var ownerId = decrypted.Value;
        if (!await existence.ExistsAsync(entityType.Key, ownerId, tenantId, ct))
        {
            var entityDisplayName =
                currentUser.Language == "ar" && !string.IsNullOrEmpty(entityType.DisplayNameAr)
                    ? entityType.DisplayNameAr
                    : entityType.DisplayNameEn;
            return new ResolvedOwner(
                null,
                Error.NotFound(
                    ErrorCodes.NotFound,
                    l["customFields.values.recordNotFound", new { entityType = entityDisplayName }]
                )
            );
        }

        return new ResolvedOwner(new MediaFileOwner(entityType.Key, ownerId), null);
    }
}
