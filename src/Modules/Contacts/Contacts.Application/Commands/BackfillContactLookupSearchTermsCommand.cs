using AstraFlow.Mediator;
using Contacts.Application.Abstractions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;

namespace Contacts.Application.Commands;

/// <summary>Operator-invoked bounded migration of existing Contact names into the shared-search index.</summary>
public sealed record BackfillContactLookupSearchTermsCommand(int BatchSize)
    : ICommand<int>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class BackfillContactLookupSearchTermsCommandHandler(
    IContactEntityLookupReader reader,
    ICurrentUser currentUser
) : IRequestHandler<BackfillContactLookupSearchTermsCommand, Result<int>>
{
    public async Task<Result<int>> Handle(
        BackfillContactLookupSearchTermsCommand request,
        CancellationToken ct
    )
    {
        if (!currentUser.IsSuperUser)
        {
            return Error.Forbidden(
                ErrorCodes.TenantAccessDenied,
                "Only a platform operator can backfill Contact search terms."
            );
        }

        if (request.BatchSize is < 1 or > 500)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Batch size must be between 1 and 500."
            );
        }

        return Result<int>.Success(await reader.BackfillAsync(request.BatchSize, ct));
    }
}
