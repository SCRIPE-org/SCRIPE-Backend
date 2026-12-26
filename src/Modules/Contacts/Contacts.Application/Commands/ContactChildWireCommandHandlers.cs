using AstraFlow.Mediator;
using Contacts.Application.Common;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Contacts.Application.Commands;

/// <summary>Handles <see cref="ContactRoleCreateWireCommand"/>.</summary>
public sealed class ContactRoleCreateWireCommandHandler(
    ISender sender,
    IIdEncryptionService idEncryption
) : IRequestHandler<ContactRoleCreateWireCommand, Result<string>>
{
    public async Task<Result<string>> Handle(
        ContactRoleCreateWireCommand request,
        CancellationToken ct
    )
    {
        if (
            !EncryptedReferenceIdParser.TryDecryptId(
                idEncryption,
                request.ContactId,
                out var contactId
            )
        )
            return WireIdResultHelper.InvalidId("Contact ID is invalid.");

        var result = await sender.Send(
            new CreateContactRoleCommand(
                contactId,
                request.RoleType,
                request.ValidFrom,
                request.ValidTo
            ),
            ct
        );
        return WireIdResultHelper.EncryptCreatedId(idEncryption, result);
    }
}

/// <summary>Handles <see cref="ContactRoleUpdateWireCommand"/>.</summary>
public sealed class ContactRoleUpdateWireCommandHandler(
    ISender sender,
    IIdEncryptionService idEncryption
) : IRequestHandler<ContactRoleUpdateWireCommand, Result>
{
    public async Task<Result> Handle(ContactRoleUpdateWireCommand request, CancellationToken ct)
    {
        if (
            !EncryptedReferenceIdParser.TryDecryptId(
                idEncryption,
                request.ContactId,
                out var contactId
            )
        )
            return WireIdResultHelper.InvalidId("Contact ID is invalid.");

        return await sender.Send(
            new UpdateContactRoleCommand(
                request.Id,
                contactId,
                request.RoleType,
                request.ValidFrom,
                request.ValidTo
            )
            {
                RowVersion = request.RowVersion,
            },
            ct
        );
    }
}

/// <summary>Handles <see cref="ContactRelationshipCreateWireCommand"/>.</summary>
public sealed class ContactRelationshipCreateWireCommandHandler(
    ISender sender,
    IIdEncryptionService idEncryption
) : IRequestHandler<ContactRelationshipCreateWireCommand, Result<string>>
{
    public async Task<Result<string>> Handle(
        ContactRelationshipCreateWireCommand request,
        CancellationToken ct
    )
    {
        if (
            !EncryptedReferenceIdParser.TryDecryptId(
                idEncryption,
                request.SourceContactId,
                out var sourceId
            )
        )
            return WireIdResultHelper.InvalidId("Source Contact ID is invalid.");

        if (
            !EncryptedReferenceIdParser.TryDecryptId(
                idEncryption,
                request.TargetContactId,
                out var targetId
            )
        )
            return WireIdResultHelper.InvalidId("Target Contact ID is invalid.");

        var result = await sender.Send(
            new CreateContactRelationshipCommand(
                sourceId,
                targetId,
                request.RelationshipType,
                request.ValidFrom,
                request.ValidTo
            ),
            ct
        );
        return WireIdResultHelper.EncryptCreatedId(idEncryption, result);
    }
}

/// <summary>Handles <see cref="ContactRelationshipUpdateWireCommand"/>.</summary>
public sealed class ContactRelationshipUpdateWireCommandHandler(
    ISender sender,
    IIdEncryptionService idEncryption
) : IRequestHandler<ContactRelationshipUpdateWireCommand, Result>
{
    public async Task<Result> Handle(
        ContactRelationshipUpdateWireCommand request,
        CancellationToken ct
    )
    {
        if (
            !EncryptedReferenceIdParser.TryDecryptId(
                idEncryption,
                request.SourceContactId,
                out var sourceId
            )
        )
            return WireIdResultHelper.InvalidId("Source Contact ID is invalid.");

        if (
            !EncryptedReferenceIdParser.TryDecryptId(
                idEncryption,
                request.TargetContactId,
                out var targetId
            )
        )
            return WireIdResultHelper.InvalidId("Target Contact ID is invalid.");

        return await sender.Send(
            new UpdateContactRelationshipCommand(
                request.Id,
                sourceId,
                targetId,
                request.RelationshipType,
                request.ValidFrom,
                request.ValidTo
            )
            {
                RowVersion = request.RowVersion,
            },
            ct
        );
    }
}

/// <summary>Handles <see cref="ContactPointCreateWireCommand"/>.</summary>
public sealed class ContactPointCreateWireCommandHandler(
    ISender sender,
    IIdEncryptionService idEncryption
) : IRequestHandler<ContactPointCreateWireCommand, Result<string>>
{
    public async Task<Result<string>> Handle(
        ContactPointCreateWireCommand request,
        CancellationToken ct
    )
    {
        if (
            !EncryptedReferenceIdParser.TryDecryptId(
                idEncryption,
                request.ContactId,
                out var contactId
            )
        )
            return WireIdResultHelper.InvalidId("Contact ID is invalid.");

        var result = await sender.Send(
            new CreateContactPointCommand(
                contactId,
                request.Type,
                request.Value,
                request.IsPrimary
            ),
            ct
        );
        return WireIdResultHelper.EncryptCreatedId(idEncryption, result);
    }
}

/// <summary>Handles <see cref="ContactPointUpdateWireCommand"/>.</summary>
public sealed class ContactPointUpdateWireCommandHandler(
    ISender sender,
    IIdEncryptionService idEncryption
) : IRequestHandler<ContactPointUpdateWireCommand, Result>
{
    public async Task<Result> Handle(ContactPointUpdateWireCommand request, CancellationToken ct)
    {
        if (
            !EncryptedReferenceIdParser.TryDecryptId(
                idEncryption,
                request.ContactId,
                out var contactId
            )
        )
            return WireIdResultHelper.InvalidId("Contact ID is invalid.");

        return await sender.Send(
            new UpdateContactPointCommand(
                request.Id,
                contactId,
                request.Type,
                request.Value,
                request.IsPrimary
            )
            {
                RowVersion = request.RowVersion,
            },
            ct
        );
    }
}
