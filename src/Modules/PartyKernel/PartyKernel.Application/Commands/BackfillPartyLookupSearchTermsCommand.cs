using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using PartyKernel.Application.Abstractions;

namespace PartyKernel.Application.Commands;

/// <summary>Operator-invoked bounded migration of existing Party names into the shared-search index.</summary>
public sealed record BackfillPartyLookupSearchTermsCommand(int BatchSize)
    : ICommand<int>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class BackfillPartyLookupSearchTermsCommandHandler(
    IPartyEntityLookupReader reader,
    ICurrentUser currentUser
) : IRequestHandler<BackfillPartyLookupSearchTermsCommand, Result<int>>
{
    public async Task<Result<int>> Handle(
        BackfillPartyLookupSearchTermsCommand request,
        CancellationToken ct
    )
    {
        if (!currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(
                ErrorCodes.TenantAccessDenied,
                "Only a platform operator can backfill Party search terms."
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
