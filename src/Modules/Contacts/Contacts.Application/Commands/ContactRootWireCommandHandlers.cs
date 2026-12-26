using AstraFlow.Mediator;
using Contacts.Application.Common;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Contacts.Application.Commands;

internal static class WireIdResultHelper
{
    public static Result<string> EncryptCreatedId(
        IIdEncryptionService idEncryption,
        Result<Guid> result
    )
    {
        if (!result.IsSuccess)
        {
            return Result.Failure<string>(result.Error);
        }

        var encryptedId = idEncryption.Encrypt(result.Value);
        return result.IsReplay() ? Result.Replay(encryptedId) : Result.Success(encryptedId);
    }

    public static Error InvalidId(string message) => Error.NotFound(ErrorCodes.InvalidId, message);
}

/// <summary>Handles <see cref="OrganizationCreateWireCommand"/>.</summary>
public sealed class OrganizationCreateWireCommandHandler(
    ISender sender,
    IIdEncryptionService idEncryption
) : IRequestHandler<OrganizationCreateWireCommand, Result<string>>
{
    public async Task<Result<string>> Handle(
        OrganizationCreateWireCommand request,
        CancellationToken ct
    )
    {
        var displayName = string.IsNullOrWhiteSpace(request.DisplayName)
            ? request.LegalName
            : request.DisplayName;
        var result = await sender.Send(
            new CreateOrganizationCommand(request.LegalName, displayName, TaxId: request.TaxId),
            ct
        );
        return WireIdResultHelper.EncryptCreatedId(idEncryption, result);
    }
}

/// <summary>Handles <see cref="PersonCreateWireCommand"/>.</summary>
public sealed class PersonCreateWireCommandHandler(
    ISender sender,
    IIdEncryptionService idEncryption
) : IRequestHandler<PersonCreateWireCommand, Result<string>>
{
    public async Task<Result<string>> Handle(PersonCreateWireCommand request, CancellationToken ct)
    {
        var result = await sender.Send(
            new CreatePersonCommand(
                request.FullName,
                request.DisplayName,
                request.GivenName,
                request.MiddleNames,
                request.FamilyName,
                null,
                null,
                null,
                request.DateOfBirth,
                request.IsMinor
            ),
            ct
        );
        return WireIdResultHelper.EncryptCreatedId(idEncryption, result);
    }
}

/// <summary>Handles <see cref="ContactUpdateWireCommand"/>.</summary>
public sealed class ContactUpdateWireCommandHandler(
    ISender sender,
    IIdEncryptionService idEncryption
) : IRequestHandler<ContactUpdateWireCommand, Result>
{
    public async Task<Result> Handle(ContactUpdateWireCommand request, CancellationToken ct)
    {
        if (
            !EncryptedReferenceIdParser.TryDecryptOptionalId(
                idEncryption,
                request.LinkedUserId,
                out var linkedUserId
            )
        )
        {
            return WireIdResultHelper.InvalidId("Linked User ID is invalid.");
        }

        if (
            !EncryptedReferenceIdParser.TryDecryptOptionalId(
                idEncryption,
                request.LinkedCustomerAccountId,
                out var linkedCustomerAccountId
            )
        )
        {
            return WireIdResultHelper.InvalidId("Linked Customer Account ID is invalid.");
        }

        return await sender.Send(
            new UpdateContactCommand(
                request.Id,
                request.Type,
                request.DisplayName,
                linkedUserId,
                linkedCustomerAccountId
            )
            {
                RowVersion = request.RowVersion,
            },
            ct
        );
    }
}

/// <summary>Handles <see cref="PersonProfileCreateWireCommand"/>.</summary>
public sealed class PersonProfileCreateWireCommandHandler(
    ISender sender,
    IIdEncryptionService idEncryption
) : IRequestHandler<PersonProfileCreateWireCommand, Result<string>>
{
    public async Task<Result<string>> Handle(
        PersonProfileCreateWireCommand request,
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
        {
            return WireIdResultHelper.InvalidId("Contact ID is invalid.");
        }

        var result = await sender.Send(
            new CreatePersonProfileCommand(
                contactId,
                request.FirstName,
                request.LastName,
                request.DateOfBirth,
                request.IsMinor
            ),
            ct
        );
        return WireIdResultHelper.EncryptCreatedId(idEncryption, result);
    }
}

/// <summary>Handles <see cref="PersonProfileUpdateWireCommand"/>.</summary>
public sealed class PersonProfileUpdateWireCommandHandler(
    ISender sender,
    IIdEncryptionService idEncryption
) : IRequestHandler<PersonProfileUpdateWireCommand, Result>
{
    public async Task<Result> Handle(PersonProfileUpdateWireCommand request, CancellationToken ct)
    {
        if (
            !EncryptedReferenceIdParser.TryDecryptId(
                idEncryption,
                request.ContactId,
                out var contactId
            )
        )
        {
            return WireIdResultHelper.InvalidId("Contact ID is invalid.");
        }

        return await sender.Send(
            new UpdatePersonProfileCommand(
                request.Id,
                contactId,
                request.FirstName,
                request.LastName,
                request.DateOfBirth,
                request.IsMinor
            )
            {
                RowVersion = request.RowVersion,
            },
            ct
        );
    }
}

/// <summary>Handles <see cref="OrganizationProfileCreateWireCommand"/>.</summary>
public sealed class OrganizationProfileCreateWireCommandHandler(
    ISender sender,
    IIdEncryptionService idEncryption
) : IRequestHandler<OrganizationProfileCreateWireCommand, Result<string>>
{
    public async Task<Result<string>> Handle(
        OrganizationProfileCreateWireCommand request,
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
        {
            return WireIdResultHelper.InvalidId("Contact ID is invalid.");
        }

        var result = await sender.Send(
            new CreateOrganizationProfileCommand(contactId, request.LegalName, request.TaxId),
            ct
        );
        return WireIdResultHelper.EncryptCreatedId(idEncryption, result);
    }
}

/// <summary>Handles <see cref="OrganizationProfileUpdateWireCommand"/>.</summary>
public sealed class OrganizationProfileUpdateWireCommandHandler(
    ISender sender,
    IIdEncryptionService idEncryption
) : IRequestHandler<OrganizationProfileUpdateWireCommand, Result>
{
    public async Task<Result> Handle(
        OrganizationProfileUpdateWireCommand request,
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
        {
            return WireIdResultHelper.InvalidId("Contact ID is invalid.");
        }

        return await sender.Send(
            new UpdateOrganizationProfileCommand(
                request.Id,
                contactId,
                request.LegalName,
                request.TaxId
            )
            {
                RowVersion = request.RowVersion,
            },
            ct
        );
    }
}
