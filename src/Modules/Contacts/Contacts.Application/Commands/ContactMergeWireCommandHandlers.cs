using AstraFlow.Mediator;
using Contacts.Application.Common;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Contacts.Application.Commands;

/// <summary>Handles <see cref="MergeCandidateCreateWireCommand"/>.</summary>
public sealed class MergeCandidateCreateWireCommandHandler(
    ISender sender,
    IIdEncryptionService idEncryption
) : IRequestHandler<MergeCandidateCreateWireCommand, Result<string>>
{
    public async Task<Result<string>> Handle(
        MergeCandidateCreateWireCommand request,
        CancellationToken ct
    )
    {
        if (
            !EncryptedReferenceIdParser.TryDecryptId(
                idEncryption,
                request.PrimaryContactId,
                out var primaryId
            )
        )
            return WireIdResultHelper.InvalidId("Primary Contact ID is invalid.");

        if (
            !EncryptedReferenceIdParser.TryDecryptId(
                idEncryption,
                request.DuplicateContactId,
                out var duplicateId
            )
        )
            return WireIdResultHelper.InvalidId("Duplicate Contact ID is invalid.");

        var result = await sender.Send(
            new CreateMergeCandidateCommand(
                primaryId,
                duplicateId,
                request.Status,
                request.MatchScore,
                request.Reason
            ),
            ct
        );
        return WireIdResultHelper.EncryptCreatedId(idEncryption, result);
    }
}

/// <summary>Handles <see cref="MergeCandidateUpdateWireCommand"/>.</summary>
public sealed class MergeCandidateUpdateWireCommandHandler(
    ISender sender,
    IIdEncryptionService idEncryption
) : IRequestHandler<MergeCandidateUpdateWireCommand, Result>
{
    public async Task<Result> Handle(MergeCandidateUpdateWireCommand request, CancellationToken ct)
    {
        if (
            !EncryptedReferenceIdParser.TryDecryptId(
                idEncryption,
                request.PrimaryContactId,
                out var primaryId
            )
        )
            return WireIdResultHelper.InvalidId("Primary Contact ID is invalid.");

        if (
            !EncryptedReferenceIdParser.TryDecryptId(
                idEncryption,
                request.DuplicateContactId,
                out var duplicateId
            )
        )
            return WireIdResultHelper.InvalidId("Duplicate Contact ID is invalid.");

        return await sender.Send(
            new UpdateMergeCandidateCommand(
                request.Id,
                primaryId,
                duplicateId,
                request.Status,
                request.MatchScore,
                request.Reason
            )
            {
                RowVersion = request.RowVersion,
            },
            ct
        );
    }
}
